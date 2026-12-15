# Difficulté et partie

> Chantier ouvert le 2026-11-19. Reprise : « on reprend la difficulté par partie ».

## Ce qui est fait

- Trois difficultés dans `OptionsManager.Difficulty` : `Banco` (Easy), `Superbanco` (Normal), `Hard`. Sauvegardée en int dans PlayerPrefs (`Difficulty`) : ajouter à la fin, ne jamais réordonner.
- Effets (inversés le 2026-11-19, validés en jeu) :

| | Sentinelle | Vie des ennemis |
|---|---|---|
| Easy | 2 touches (moitié de la vie) | ×1 |
| Normal | 2 touches | ×2 |
| Hard | one-shot | ×2 |

  - Vie ×2 appliquée sur la **vie de base** (`EnemyHealth.GetBaseMaxHealth`) → deux fois plus de pips normaux, pas de pips bonus. Le modificateur de niveau (`ModifierApplier`, ancienne roue de la fortune) reste par-dessus, en pips bonus.
  - Concerne tout ce qui passe par `EnemyHealth` : Hitters, Grabbers, Bloats, Blinders, zombies du boss. Pas le Swarm ni BrightEyes (vie gérée à part). Le multi suit.
- **Difficulté = choix de partie, façon Isaac** (commit 10203ab8, validé en jeu) :
  - Solo > New Game : les lignes du menu laissent la place à Easy / Normal / Hard (côte à côte, gauche / droite, Normal présélectionné). Valider enregistre la difficulté et lance la partie ; Retour revient au menu.
  - Continue et l'écran de choix de niveaux relisent la difficulté enregistrée.
  - Ligne Difficulté retirée de tous les panneaux Options (menu et pause) : masquée au lancement par `OptionsPanelUI`, les lignes suivantes remontent. Plus moyen de la changer en cours de partie.
  - Les trois lignes (Easy, Normal, Hard) sont dans le panneau Solo du MainMenu, branchées sur `SoloPanelUI`. Sans elles, New Game lance directement (avertissement Console).
- **Difficulté en multi** (2026-11-22) : étape Difficulté dans `MultiStartUI`, juste avant le choix du niveau (Race : Mode → Manches → Difficulté → Niveau ; Coin Race : Mode → Durée → Difficulté → Niveau). Easy / Normal / Hard côte à côte (`difficultyRoot`, Horizontal Layout Group), Normal présélectionné à chaque fois (pas de mémoire, décidé). Mêmes clés de texte que le solo.
- **Légende de la difficulté** (2026-11-24, 592b8a79) : texte sous les choix, solo (`SoloPanelUI`) et multi (`MultiStartUI`), champ `difficultyLegend`, clés `difficulty.easy/normal/hard.desc`. Easy : sentinelle en deux coups ; Normal : + ennemis deux fois plus de vie ; Hard : sentinelle en un coup + ennemis deux fois plus de vie. Tiret en début de ligne (★ ou • probablement absents de la police).
  - Difficulté de **match** dans `OptionsManager` (`SetMatchDifficulty`), en mémoire seulement : jamais écrite dans PlayerPrefs, la partie solo n'est pas touchée. Les manches qui rechargent la scène la gardent. Effacée à l'arrivée sur le MainMenu (`MainMenuUI.Awake`) et par `SetDifficulty` (New Game solo).
  - Lignes non branchées : étape sautée (avertissement), le match prend la difficulté du solo.

## À faire tout de suite

- Ligne de Sheet VF à ajouter (FR à écrire par l'utilisateur) :

| Clé | EN | FR | Contexte | Source |
|---|---|---|---|---|
| options.hard | Hard | | Choix de difficulté à New Game | SoloPanelUI.cs |

  `options.easy` et `options.normal` sont maintenant lues par `SoloPanelUI` (source à mettre à jour dans la Sheet). `options.difficulty` n'est plus affichée nulle part.

## Bilan de partie et marques de fin de jeu (codé et validé le 2026-11-19)

Pas de marque par niveau : c'est la partie complète qui compte.

| Marque | Condition sur la partie |
|---|---|
| Finished | dernier niveau de la campagne réussi |
| Survivor | chaque niveau réussi au premier essai (`LevelStatsTracker.AttemptCount` : mort, Restart, quitter / Continuer rechargent le niveau = un essai) |
| Ghost | l'essai réussi de chaque niveau sans détection (recommencer est permis) |
| Ghost Survivor | les deux dans la même partie |

- `LevelProgressionManager` : bilan de partie (`RunSurvivor`, `RunGhost`, `RunUnranked`, `RunFinished`) enregistré avec la sauvegarde, remis à neuf à New Game, mis à jour à chaque niveau réussi. Au dernier niveau, les marques s'ajoutent à la difficulté de la partie (`GetEndingMarks(difficulté)`), **permanentes** : ni New Game ni le changement d'ordre du catalogue ne les effacent.
- Pas de bilan pour un niveau lancé hors MainMenu, ni en rejouant après la fin du jeu.
- Toute aide du DevPanel (option cochée, « Essais remis à 1 ») → partie non classée, aucune marque.
- Boss Rush Hour IV : pas d'écran de victoire classique ; la victoire est enregistrée par `BossEndRun.End` (trigger B). **Branchement pas encore vu en jeu** : à vérifier la prochaine fois que le boss est joué en entier depuis le MainMenu (Console : « Jeu termine en … »).
- Dernier niveau = dernier du catalogue : le boss en build démo, le dernier de la liste complète sinon.
- Test : DevPanel (F1) > « Simuler la fin du jeu (marques) » (bilan de la partie en cours, aides du DevPanel ignorées), « Voir les marques », « Effacer les marques ».

## Écran de fin : piste « fiche participant » (2026-11-19, rien de tranché)

Idée de l'utilisateur : plutôt qu'un texte organique, une fiche comptable dans l'esprit du lore (l'émission note son participant). Partie fixe = la fiche (lisible), le ton passe par les mentions et le verdict.

> Fiche participant — bilan de votre prestation
> Nombre de détections : 26 (si zéro : « Spectre »)
> Nombre de morts : 3 (si zéro : « Trompe la mort ! »)
> Verdict : …

Exemples de verdicts donnés : Spectre + Trompe la mort en Easy → « Trop facile ! Vous devriez essayer en mode Normal » (même logique en Normal → Hard) ; trop de morts → « Pas terrible » ; trop de détections → « Un éléphant dans un magasin de porcelaine ».

Spectre + Trompe la mort = Ghost Survivor, identifiable d'un coup d'œil.

**À décider** :
1. « Morts » = essais ratés (mort + Restart + quitter, cohérent avec Survivor, mais un Restart s'affiche comme une mort) ou vraies morts seulement (plus honnête, mais Restart avant de mourir → faux « Trompe la mort »). Variante : deux lignes, morts et abandons, « Trompe la mort » si les deux sont à zéro.
2. Détections = dans les essais réussis seulement (zéro = Spectre = Ghost, cohérent avec le code) ou dans tous les essais (chiffre plus parlant, Spectre plus dur que Ghost).
3. Règles du verdict, dans l'ordre (ébauche, textes à l'utilisateur) : Spectre + Trompe la mort en Easy / Normal / Hard ; morts > seuil ; détections > seuil ; sinon neutre ; partie non classée (DevPanel). Seuils réglables dans l'Inspector. Les deux à la fois (trop de morts et de détections) : premier verdict qui colle, ou texte dédié ?

Côté code : il faudra deux compteurs cumulés sur la partie (aujourd'hui le bilan ne garde que des oui / non).

## Écran de complétion : étoiles et secrets (note de l'utilisateur, 2026-12-01) — **après la démo** (décidé le 2026-12-03)

Écran de complétion **après l'écran noir de fin** (fin du boss), avec :

- « 2 morts » → compteur d'étoiles, **4 étoiles** au maximum. Classement selon le nombre de morts :

| Morts | Étoiles |
|---|---|
| 0 | 4 |
| 1 à 5 | 3 |
| 6 à 15 | 2 |
| 16 et plus | 1 |

- Compteur d'étoiles : fond orange, étoiles obtenues en blanc.
- « Secrets trouvés : 3/10 » (boîtes de céréales cachées, voir `CE_QUI_RESTE_A_FAIRE.md`).

Reste ouvert : la question 1 ci-dessus (ce qu'on compte comme une mort : vraies morts ou aussi Restart / quitter).

**Discussion du 2026-12-01 :**
- **Décidé** : afficher « Niveaux réussis du premier coup : 16/22 » (régularité : pardonne le niveau maudit ; 22/22 = Survivor).
- **Penche pour (« peut-être »)** : nombre de morts **au total** sur la partie, plutôt qu'une moyenne par niveau. Moyenne = même classement (total ÷ nombre de niveaux), lisible seulement si le nombre de niveaux change ; médiane écartée : vaut 0 pour la plupart des joueurs (morts concentrées sur quelques niveaux). Le barème d'étoiles ci-dessus est déjà en total.
- **Décidé** : « Morts » = **vraies morts seulement**. Les Restart / quitter sont déjà punis par « réussis du premier coup » (un Restart casse le premier coup) : les deux chiffres se partagent le travail. Répond à la question 1 ci-dessus.
- **Décidé** : **quitter ne compte pas** (le joueur qui doit partir n'est pas puni ; même logique que Celeste, où seuls les morts et le Retry comptent). Un essai raté = une mort ou « Recommencer le niveau » depuis le menu pause, rien d'autre. Vaut aussi pour Survivor (même compteur). À faire dans le code : aujourd'hui chaque chargement du niveau ajoute un essai (`LevelStatsTracker`), il faut distinguer le retour après un quitter.
- Difficulté : une mort ne veut pas dire la même chose selon le mode (Easy : deux tirs avant de mourir). Les tirs reçus mesurent plutôt la discrétion (axe détections / Spectre), pas la réussite.
- Côté code : compteur cumulé sur la partie à ajouter (le bilan ne garde que des oui / non) ; `LevelStatsTracker.AttemptCount` donne déjà les essais par niveau.

## Écran bilan, première version (codée et validée le 2026-12-01)

Déroulé : fin du boss → écran noir (2 s sans appui possible, comme avant) → premier appui = **bilan** → **appui long 2 s** sur A / Entrée = menu principal.

| Ligne | Valeur | Source |
|---|---|---|
| Niveaux réussis du premier coup | 16/22 | `RunFirstTry` / `RunLevelsDone` |
| Nombre de détections sentinelle | total | détections de l'essai réussi de chaque niveau (`RunDetections`) |
| Nombre de morts | total | vraies morts de la partie (`RunDeaths`, compté dès `OnDying`) |
| Secrets trouvés (**fait** le 2026-12-15, ligne cachée si aucun secret dans le jeu) | 37/200 | `CollectibleManager.GetPermanentCount()` / `TotalSecrets` (total du jeu, plus par niveau : voir `CE_QUI_RESTE_A_FAIRE.md`). Collectibles secrets (boîtes de céréales). **Décidé le 2026-12-15 : par partie**, New Game remet la liste à zéro. Déjà le cas dans le code (`ResetProgression` → `CollectibleManager.ResetAllCollectibles`), à vérifier : l'appel est sauté si `CollectibleManager.Instance` n'existe pas encore (créé à la demande) au moment du New Game. Confirmé « pour commencer » après discussion : friction connue (un secret raté = refaire toute la partie, on ne rejoue pas un niveau seul en cours de partie). Piste pour plus tard si ça gêne : voie double, collection gardée pour toujours + bilan qui compte cette partie seulement |
| Maintenir A pour quitter | | `endrun.holdquit` ({0} = A manette, `input.enter` « Entrée » au clavier) |

- Code : `EndRunSummaryUI` (Boss/) construit l'écran par le code, rien à poser dans la scène ; police KeeponTruckin, libellés orange FFA802, valeurs blanches. Posé dans le **CanvasBave** (bave TV, cadre TV par-dessus) avec son propre fond noir ; `BossEndRun` efface alors son image noire. Sans CanvasBave : Canvas Overlay de secours.
- Appui long : texte rouge (0.31, 0, 0, rouge des menus du MainMenu) qui se remplit de jaune FFA802 de gauche à droite en 2 s, lâcher = jauge à zéro ; l'appui qui ouvre le bilan doit d'abord être relâché. Réglages sur BOSSENDRUN (Level_TrafficJam_04, Root > ExclusionsSwap) : Hold To Quit, Quit Base Color, Quit Fill Color.
- Compteurs dans `LevelProgressionManager` (sauvegardés, remis à zéro à New Game, seulement pendant une vraie partie lancée depuis MainMenu ; un niveau rejoué en cours de partie n'est pas recompté).
- Essais (`LevelStatsTracker`) : PlayerPrefs garde maintenant les essais **ratés** ; une mort ou « Recommencer le niveau » (pause) en ajoute un, au plus un par chargement ; quitter puis Continuer ne compte plus. Survivor et « First try ! » suivent la même règle.
- Textes : Sheet, `endrun.*` et `input.enter`, FR de l'utilisateur.
- Pas encore : étoiles, messages personnalisés, fiche participant.
- Tester sans jouer toute la partie : jouer quelques niveaux depuis MainMenu, puis lancer la scène du boss directement : le manager recharge les compteurs sauvegardés (le boss lui-même n'est pas compté).

## Suite

1. **Écran de fin du boss** plus travaillé (aujourd'hui `DemoEndPanel`, simple écran d'options) : un texte selon la difficulté, plus Ghost / Survivor / Ghost Survivor de la partie (`RunGhost`, `RunSurvivor`, `RunUnranked`). Textes et forme : l'utilisateur.
2. **Affichage des marques sur l'écran de choix de niveaux** (dispo en fin de jeu) : un seul emplacement, pas par ligne. Visuel à décider par l'utilisateur.

## Constats

- `OptionsManager` n'existe que dans le MainMenu : un niveau lancé directement depuis l'éditeur reste en ×1 et sentinelle par défaut. Piste : le faire se créer tout seul s'il manque (non décidé).
- Dans le panneau Options, une valeur se change avec gauche / droite ; l'appui sur le bouton ne fait rien.
