# Mise en route de session

Lu à chaque démarrage. L'architecture du jeu est dans `Assets/Project/CLAUDE.md`.

## Outils à connaître
- Skill **unity-scenes** : lire les `.unity` / `.prefab` (guid vers asset, qui utilise un prefab ou un script, overrides d'une instance, fileID vers nom de GameObject). Toute enquête dans une scène ou un prefab passe par lui, **jamais de grep à la main dans les `.unity`**.
- Avant de fouiller une scène : si la réponse se voit en deux secondes dans l'éditeur (« c'est un prefab ? », « le champ est rempli ? »), **demander à l'utilisateur**.

## Où sont les docs de suivi
- `NOTES_PLAYTEST.md` : boîte de réception brute (F2 en jeu, notes dictées).
- `RAPPORT_PLAYTEST.md` : actions propres à un niveau, une session par section.
- `CE_QUI_RESTE_A_FAIRE.md` : bugs, design, tech, polish qui dépassent un niveau.
- Un doc par gros chantier : `BOSS_RUSH_HOUR_IV.md`, `VF_DEMO.md`, `REFONTE_UI.md`, `DIFFICULTE_ET_PARTIE.md`, `MULTIJOUEUR_LOCAL.md`, `PASSAGE_EN_PRODUCTION.md`, `OUTILS_FORMES.md`, `EFFETS_PROFONDEUR.md` (depth fade : possibles, blob shadow), `SUIVI_MARQUEE_LIGHTS.md` (marquees à enfoncer, niveau par niveau), `SORTIE_DEMO.md` (le monde réel : build, version, envoi, testeurs, licences), `DOSSIER_EDITEUR.md` (ce qu'on montre à un éditeur : vidéo, pitch deck, build), `OPTIMISATION.md` (perfs : mesures, pistes, Static), `MUSIQUE_SAMPLES.md` (sources de samples musique et SFX), `PROJECTION_FEATURES.md` (chiffrage tech / design des features envisagées : coop, 4 joueurs, en ligne…)…
- Une prise de note de l'utilisateur hors de ces docs : la ranger dedans (par niveau → RAPPORT, sinon → CE_QUI_RESTE ou le doc du chantier).

## Git
- Une seule machine en pratique (l'autre est rarissime) : ne pas poser la question « l'autre poste a-t-il poussé ? ».
- Au démarrage : `git status` et dernier commit. Modifs en attente : les commiter sans demander (diff --stat vérifié).
- Exception (2026-11-26) : une scène ou un prefab dont le changement est gros et inexpliqué (objets supprimés, prefabs remplacés, volume sans rapport avec le sujet) n'est **jamais** commité sans l'avis de l'utilisateur, même au démarrage : le signaler en décrivant ce qui a changé, il décide.
- `Assets/Project/Fonts/KeeponTruckin SDF.asset` est toujours modifié (police TMP en mode Dynamic) : ne pas le commiter avec le reste.

## Reprise de chantier
Résumer l'état en quelques lignes, demander l'intention du jour, ne pas partir lire le code tout de suite.

## Méthode (audit du 2026-11-16)
- Mise en scène à plusieurs déclencheurs (événements, triggers, délais, fondus) : d'abord un **tableau du déroulé** (temps, événement, ce qui part, état obtenu), validé avec l'utilisateur, puis le code.
- Avant de proposer un branchement : **lire ce qui est déjà branché** dans la scène (UnityEvents, délais, durées, priorités, objets actifs).
- Rythme testé → commité : pas plus de deux ou trois morceaux non testés à la fois.
- Sheet VF (inventaire_VF_demo) : **par défaut c'est Claude qui écrit dedans** (connecteur Google Sheets, onglet « Untitled ») et qui fait l'export vers `Loc.csv`, sans demander à l'utilisateur de le faire. Le français reste à l'utilisateur : FR vide s'il ne l'a pas donné, sinon recopier le sien tel quel.
