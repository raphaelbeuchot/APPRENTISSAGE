# Victory Sequence — Documentation Technique

## Vue d'ensemble

Quand le joueur atteint la GoalDoor, une séquence en plusieurs étapes se déclenche :

```
GoalDoor → VictoryScale → VictoryUI → Wipe → PostVictorySequencer
```

> **Mise à jour du 2026-12-04 (prime sur le détail plus bas) :**
> - **VictoryScale** : plus jamais sautable (`PlayerVictoryScale.allowSkip` décoché par défaut).
> - **Caméras** : CM_Victory supprimée du prefab TRANSITIONROOM, CM_TransitionRoom décochée. CM_NormalMode reste en direct jusqu'au chargement (le TargetGroupProxy, figé en début de séquence, garde son bonus d'approche de porte).
> - **Recadrage** (`PostVictorySequencer.ShiftNormalCameraFraming`, dès 5a) : selon le Z du joueur entre la GoalDoor et la porte de TransitionRoom (`framingEndBeforeDoor` = −1 : fin 1 m après), Group Framing Center Offset Y → 0, Hard Look At Offset Y → 0.5, Follow Offset Y → 0, FOV → 40. Valeurs par défaut dans le code : pour un réglage commun, changer le code, pas d'Apply du VictoryManager (il vide les objets de scène).
> - **Approche de la porte** (`TargetGroupProxy`) : bonus de Y jusqu'à +10 ajouté au Y de MainSentinel sur les 10 derniers mètres avant GoalDoorNew.
> - **Portes** : déplacement bloqué (`isFrozen`, autres commandes libres) jusqu'à la levée de la porte d'entrée, et dès la fermeture de la porte de TransitionRoom.
> - Essais abandonnés : geler la caméra 1 m avant la porte (cibles retirées = écran noir, Brain coupé = saccade).

---

## Scripts impliqués

| Script | GO | Rôle |
|---|---|---|
| `LevelManager.cs` | LevelManager | Orchestre toute la séquence |
| `PlayerVictoryScale.cs` | Player | Anime les ghost meshes + fire event OnVictoryScaleComplete |
| `VictoryUI.cs` | Canvas | Overlay victoire (fond + textes) |
| `PostVictorySequencer.cs` | LevelManager | Orchestre la séquence post-wipe (5a→5b→5c+5d→CM→lights→6a) |
| `LevelStatsTracker.cs` | LevelManager | Suivi des stats (tentatives, kills, détections…) |
| `SentinelCycleManager.cs` | SentinelCycleManager | Cycle 1-2-3 soleil + stop visuel victoire |
| `CycleReactiveRenderer.cs` | Bulbes de la sentinelle | Réagit aux états du cycle (matériaux + pulse) |
| `DecorExitSequencer.cs` | LevelManager | Expulse les props du décor selon position relative au pivot |
| `EndCurtainRise.cs` | EndCurtain | Lève le rideau de fin de sa propre hauteur |
| `DoorBasic.cs` | Porte TransitionRoom | Porte générique : bouton, InteractBubble, montée/descente, events |
| `DoorButtonFX.cs` | Bouton TransitionRoom | 3 matériaux selon état (idle / open / closed) |
| `TransitionRoomDoor.cs` | Porte TransitionRoom | Enable() + message CommentPanel + séquence franchissement |
| `DoorEnterTrigger.cs` | EnterTrigger TransitionRoom | Trigger seuil de porte → déclenche la séquence de chargement |

---

## Flow détaillé

### 1. GoalDoor atteinte (`LevelManager.OnPlayerReachedGoal`)
- `LevelStatsTracker.OnLevelCompleted()` — enregistre stats + reset compteur tentatives
- `player.enabled = false` — freeze le joueur
- **Vue basse verrouillée** (2026-10-10) : `CameraPanningExtension.LockViewToggle()` sur toutes les extensions → la bascule Y/V ne fait plus rien jusqu'à la fin du niveau (sinon la vue basse reprend la priorité sur `CM_Victory` / `CM_TransitionRoom`)
- Lance `PlayerVictoryScale.TriggerScale()`

### 2. VictoryScale (`PlayerVictoryScale`)
- Cache le mesh joueur (`SkinnedMeshRenderer.enabled = false`)
- Spawn N ghost meshes (billboards, `VictoryGhostBillboard`) en vagues espacées de `delayBetweenWaves`
- **Skip** : n'importe quelle touche après `skipGracePeriod` (0.3s) spawn tous les ghosts restants immédiatement
- Ghost renderQueue = `3000 + (waveCount - 1 - index)` — s'affichent devant le fond UI
- Quand terminé : fire `OnVictoryScaleComplete` (ne détruit PAS les ghosts, c'est VictoryUI qui s'en charge)

### 3. VictoryUI — Show (`VictoryUI.ShowCoroutine`)

**Séquence :**
1. `SentinelCycleManager.StopCycleForVictory()` — arrête cycle + audio + fire `OnCycleChanged(GreenLight)` → tous les `CycleReactiveRenderer` passent en matériau neutre (plus de pulse)
2. **Fond fade in** (`bgFadeDuration` = 0.4s) — le fond coloré apparaît progressivement sur les ghosts
3. **Kill ghosts** — détruits une fois couverts par le fond
   - **3a (2026-10-10)** — `PostVictorySequencer.OnVictoryScreenCovered()` : retour forcé en vue normale si le joueur était en vue basse (`CameraPanningExtension.ForceNormalView()`), puis `SetActive(false)` sur chaque GO de **`objectsToHideOnVictory`** (Inspector du VictoryManager, header « Fin du VictoryScale »). Invisible pour le joueur : la scène est sous le fond. Astuce : ranger le décor à cacher sous des parents vides (ex. `ROAMING OBSTACLES`, `BUILDINGS DECOR` dans TrafficJam_01) et mettre seulement les parents dans la liste.
4. **Container visible** (`localScale = 1`) — les textes apparaissent dans le layout
5. **Slides séquentiels** (`textSlideDuration` = 0.35s) :
   - Titre "LEVEL COMPLETE" : slide depuis la gauche → centre + son `titleSlideSound`
   - Quand le titre est arrivé : "Essais : X" slide depuis la droite → centre + son `essaisSlideSound`
6. `timeScale = 0` — pause
7. Attend un input (n'importe quelle touche)

**Skip Texts** (case du `VictoryUI`, 2026-12-04) : après l'étape 3a, ni textes ni attente : le wipe (4) part tout de suite. Le VictoryScale et le ménage sous le fond restent. (La case `skipVictoryUI` du LevelManager saute tout l'écran, ménage compris : ne pas l'utiliser.)

**Quand l'écran s'affiche** (2026-12-04, `VictoryUI.PickCase`) : sinon il est sauté comme avec Skip Texts.

| Priorité | Condition | Titre (clé) | Sous-texte (clé, clignote) |
|---|---|---|---|
| 1 | `SentinelCycleManager.CycleCount == 1` (fini avant le premier Release) | `victory.rocket` | `victory.rocket.sub` |
| 2 | premier essai | `victory.complete` (levelCompleteMessage) | `victory.firsttry` (firstTryMessage) |
| 3 | essais > `lateAttemptsThreshold` (5) | `victory.late` | `victory.late.sub` ({0} = essais ratés) |

Console : `[VictoryUI] Essais X, cycles Y -> ecran Z`.

### 4. Wipe (`VictoryUI.WipeCoroutine`)
- `timeScale = 1`
- `CM_Victory.Priority = cm_victoryPriority` — Cinemachine blend vers la caméra victoire
- `slideContainer` slide vers la droite (hors écran) + `colorBackground` fade out simultanément
- Fire `OnWipeComplete`

### 5. Post-victoire (`PostVictorySequencer.StartPostVictorySequence`)

**5a — GoalDoor disparaît**
- Suppression instantanée du GO GoalDoor + son associé
- `PlayerVictoryScale.ShowPlayerMesh()` — mesh joueur restauré
- `player.enabled = true` — reprise du contrôle immédiate

**5b — Lights out en à-coups**
- 3 flashs successifs espacés de 1s sur le `ColorAdjustments.colorFilter` du Global Volume
- Couleurs : `(206,223,255)` → `(156,191,255)` → `(107,160,255)` (teinte finale)
- Effet saccadé (snap, pas de lerp) — simule des lumières qui s'éteignent une par une
- Un son optionnel par palier (`lightsOutSounds[i]`)

**5c — Vidage du décor (`DecorExitSequencer`)**
- Collecte tous les GOs avec Renderer, sauf :
  - `ParticleSystemRenderer` (ignorés systématiquement)
  - layer/tag `Ground` (vérifié sur toute la hiérarchie)
  - tag `Player` ou composant `PlayerPhysicsMovement`
  - composant `EndCurtainRise` (l'EndCurtain monte séparément)
  - composant `Camera` dans la hiérarchie
  - composant `Canvas` dans la hiérarchie
  - composant `LevelManager` à la racine
  - GOs dans `Manual Exclusions` (TransitionRoom, StartRoom, triggers…)
- La position X du joueur **au moment du lancement** (= position à la GoalDoor) définit les directions :
  - X < player.X → **-X**
  - X > player.X → **+X**
  - `upChance` (0-1) : probabilité aléatoire par GO de partir vers **+Y** plutôt que sur le côté
  - tag `Sentinel` → **-Z**
- `DecorExitPivot` GO conservé uniquement pour s'auto-exclure de la liste des props à expulser

**5c+5d — Vidage décor + EndCurtain (parallèle)**
- Les deux se déclenchent simultanément — on attend que les deux soient terminés
- EndCurtain monte de sa propre hauteur (lue via `Renderer.bounds`)

**5d+ — Après le rideau levé**
- `CM_TransitionRoom.Priority = cm_transitionRoomPriority` — Cinemachine blend vers la caméra TransitionRoom
- Global Volume lights-out : **fade-out progressif** sur `volumeFadeOutDuration` (1.5s par défaut, 0 = coupure immédiate) + son "allumage lumiere transition room"
- `objectsToHide` : Renderers désactivés (Ground, murs, props du niveau…) — la TransitionRoom reste visible

**6 — TransitionRoom révélée**
- La TransitionRoom est présente dans la scène depuis le début, cachée derrière l'EndCurtain
- Elle apparaît sans chargement une fois le rideau levé

**6a — Porte niveau N+1 (`DoorBasic` + `TransitionRoomDoor`)**

Flow :
1. `PostVictorySequencer` appelle `TransitionRoomDoor.Enable()` → délègue à `DoorBasic.Enable()`
2. Joueur s'approche du **Bouton** → `InteractBubble` apparaît (auto, géré par `InteractBubble`)
3. Press X (porte fermée) → porte monte + `CommentPanel.ShowPersistent(doorOpenMessage)` + `DoorButtonFX` → `materialOpen`
4. Joueur recule au-delà de `closeDistance` → porte redescend + `CommentPanel.Hide()` + `DoorButtonFX` → `materialIdle` + bulle réactivée
5. Joueur franchit l'**`EnterTrigger`** (`DoorEnterTrigger`) → `TransitionRoomDoor.OnPlayerEntered()`
   - `DoorBasic.ForceClose()` → porte redescend + `DoorButtonFX` → `materialClosed` + bulle reste off
   - Attend fin animation fermeture + `delayAfterClose` (1s)
   - `SceneFader.FadeToSceneWithLoadingScreen(nextScene)` → fade noir → LoadingScreen → Niveau N+1

---

## LevelStatsTracker

Singleton sur le GO LevelManager. Statistiques suivies :

| Stat | Déclencheur |
|---|---|
| `AttemptCount` | PlayerPrefs `"Attempts_" + sceneIndex`, incrémenté à Awake, reset à OnLevelCompleted |
| `DeathCount` | `PlayerHealth.OnDeath` |
| `ShotReceivedCount` | `PlayerHealth.TakeSentinelShot()` |
| `DetectionCount` | `PlayerDetectionFeedback.OnDetected()` |
| `KillCount` | `GameManager.OnEnemyKilled()` |
| `ElapsedTime` | Timer interne (pause/resume via `PauseTimer`/`ResumeTimer`) |

---

## Système Sentinel — Arrêt au moment de la victoire

`SentinelCycleManager.StopCycleForVictory()` :
1. Appelle `StopCycle()` — arrête le timer, les coroutines, tous les sons
2. Fire `OnCycleChanged(GameState.GreenLight)` — tous les `CycleReactiveRenderer` :
   - Changent vers `materialGreenLight`
   - Stoppent leur coroutine de pulse

**Important** : utiliser `StopCycleForVictory()` et non `StopCycle()` seul — sinon les bulbes restent dans leur état pulsing.

---

## Visibilité joueur — Note technique

`PlayerVictoryScale.TriggerScale()` désactive `SkinnedMeshRenderer` (jamais re-activé automatiquement).
Pendant les étapes 2-4, la camera est sur CM_Victory → le joueur invisible est hors-cadre.
`PostVictorySequencer` appelle `ShowPlayerMesh()` en 5a → le joueur est visible dès la reprise du contrôle.

---

## Hiérarchie Canvas recommandée

```
Canvas                          ← VictoryUI.cs est ici
├── ColoredBackground           ← colorBackground (Image plein écran, CanvasGroup)
└── VictoryPanel                ← slideContainer (RectTransform)
    ├── LevelCompleteText       ← levelCompleteText (TMP)
    └── AttemptsText            ← attemptsText (TMP)
```

**Règles importantes :**
- `ColoredBackground` est **frère** de `VictoryPanel` (pas enfant) — sinon il slide avec le wipe
- `ColoredBackground` : Image alpha=255 (opaque), CanvasGroup alpha=0 au départ (géré par code)
- `VictoryPanel` : RectTransform centré, les textes aux positions désirées dans le layout

---

## Hiérarchie scène recommandée (nouveaux GOs)

```
Scene
├── LevelManager                ← PostVictorySequencer + DecorExitSequencer ici
├── DecorExitPivot              ← GO vide, centré dans la zone de jeu
├── EndCurtain                  ← prop metalshutter de fin + EndCurtainRise.cs
└── TransitionRoom              ← caché derrière EndCurtain, dans Manual Exclusions
    ├── Bouton                  ← InteractBubble + DoorButtonFX
    ├── Door                    ← mesh porte + DoorBasic + TransitionRoomDoor
    ├── EnterTrigger            ← Collider trigger + DoorEnterTrigger
    └── ...                     ← reste du décor TransitionRoom
```

---

# Guide de Setup — Nouveau Niveau

> Checklist complète pour reproduire la Victory Sequence dans un nouveau niveau.

## Étape 1 — VictoryUI (Canvas)

- [ ] Créer un Canvas avec `VictoryUI.cs`
- [ ] Enfants : `ColoredBackground` (Image + CanvasGroup) + `VictoryPanel` (RectTransform)
  - `VictoryPanel` contient `LevelCompleteText` (TMP) et `AttemptsText` (TMP)
- [ ] Assigner tous les champs dans l'Inspector (voir tableau Inspector VictoryUI ci-dessus)
- [ ] `CM_Victory` : CinemachineCamera dédiée, Priority=0 au repos

## Étape 2 — LevelManager

- [ ] Vérifier que `LevelManager.cs` est présent sur le GO LevelManager
- [ ] Assigner `goalDoor` / `goalDoorNew`, `player`, `victoryUI`
- [ ] Ajouter `LevelStatsTracker.cs` sur le même GO

## Étape 3 — PostVictorySequencer

- [ ] Ajouter `PostVictorySequencer.cs` sur le GO LevelManager
- [ ] Créer un Global Volume dédié `PostVictory Volume` (weight=0 au départ)
  - Profil : `ColorAdjustments` avec `colorFilter` overridé sur `(107,160,255)`
- [ ] Assigner dans l'Inspector :
  - `Global Volume` → le PostVictory Volume
  - `Lights Out Colors` → 3 couleurs (valeurs par défaut conseillées)
  - `Lights Out Sounds` → 3 sons (optionnel)
  - `Goal Door Sound` → son de disparition (optionnel)
  - `Decor Exit` → composant DecorExitSequencer (étape 4)
  - `End Curtain` → composant EndCurtainRise (étape 5)
  - `Cm Transition Room` → CinemachineCamera dédiée (Priority=0 au repos)
  - `Objects To Hide` → GOs dont le Renderer s'éteint après le rideau (Ground, murs, props…)
  - `Allumage Lumiere Transition Room` → son joué au moment du switch (optionnel)
  - `Transition Room Door` → composant TransitionRoomDoor (étape 6)

## Étape 4 — DecorExitSequencer

- [ ] Ajouter `DecorExitSequencer.cs` sur le GO LevelManager (ou VictoryManager)
- [ ] Tagger le bloc Sentinel avec le tag `Sentinel`
- [ ] Ajouter dans `Manual Exclusions` : `TransitionRoom`, `StartRoom`, triggers, tout GO qui ne doit pas bouger
- [ ] Vérifier que les props de sol/murs fixes ont bien le layer ou tag `Ground`
- [ ] *(Optionnel)* Créer un GO vide `DecorExitPivot` et lui donner le tag `DecorExitPivot` — sert uniquement à s'auto-exclure des props expulsés (la direction gauche/droite est calculée sur le X du joueur, pas du pivot)
- [ ] Debug : clic droit sur le composant → **"Debug — Lister les targets DecorExit"** pour vérifier les inclusions/exclusions avant de tester en Play

## Étape 5 — EndCurtain

- [ ] Placer le prop EndCurtain (metalshutter) devant la TransitionRoom
- [ ] Ajouter `EndCurtainRise.cs` sur ce GO
- [ ] Assigner `Rise Sound` (optionnel)
- [ ] Ajuster `Rise Duration` selon la hauteur du rideau (1.2s par défaut)
- [ ] **Note** : la hauteur est calculée automatiquement via `Renderer.bounds` — pas de point cible à assigner

## Étape 6 — TransitionRoom

- [ ] Construire la TransitionRoom derrière l'EndCurtain (cachée au départ)
- [ ] L'ajouter dans `Manual Exclusions` du `DecorExitSequencer`

### Bouton (enfant de TransitionRoom)
- [ ] GO avec mesh bouton + `InteractBubble.cs` + `DoorButtonFX.cs`
- [ ] Assigner dans `DoorButtonFX` :
  - `Door` → le composant `DoorBasic` (sur le GO Door)
  - `Button Renderer` → le Renderer du mesh bouton
  - `Material Idle` / `Material Open` / `Material Closed` → 3 matériaux

### Porte (enfant de TransitionRoom)
- [ ] GO avec mesh porte + `DoorBasic.cs` + `TransitionRoomDoor.cs`
- [ ] Assigner dans `DoorBasic` :
  - `Interact Bubble` → le composant `InteractBubble` du GO Bouton
  - `Close Distance` → 4
  - `Open Duration` → 0.8s / `Close Duration` → 0.8s
  - `Start Enabled` → **false**
  - `Open Sound` / `Close Sound` (optionnel)
- [ ] Assigner dans `TransitionRoomDoor` :
  - `Door` → le composant `DoorBasic` (même GO)
  - `Door Open Message` → texte affiché dans CommentPanel (ex: "Continue")
  - `Delay After Close` → 1s

### EnterTrigger (enfant de TransitionRoom)
- [ ] GO vide avec `Collider` trigger + `DoorEnterTrigger.cs`
- [ ] Placer dans l'encadrement intérieur de la porte (côté TransitionRoom)
- [ ] Assigner `Door` → le composant `TransitionRoomDoor`
- [ ] L'ajouter dans `Manual Exclusions` du `DecorExitSequencer`

---

## Auto-assign — Principe

Certains champs de `PostVictorySequencer` sont auto-assignés à l'`Awake` si laissés vides dans l'Inspector.
**Règle** : on n'auto-assigne que ce qui est **garanti unique en scène** et **null-safe** en cas d'absence.

| Champ | Méthode | Condition |
|---|---|---|
| `player` | `FindObjectOfType<PlayerPhysicsMovement>()` | 1 par niveau |
| `goalDoor` | `FindObjectOfType<GoalDoor>().gameObject` | 1 par niveau (à vérifier) |
| `targetGroupProxy` | `FindObjectOfType<TargetGroupProxy>()` | Null-safe si absent |
| `decorExit` | `GetComponent<DecorExitSequencer>()` | Même GO, garanti |
| `endCurtain` | `FindObjectOfType<EndCurtainRise>()` | 1 par niveau |
| `transitionRoomDoor` | `FindObjectOfType<TransitionRoomDoor>()` | 1 par niveau (enfant de TransitionDoorPrefab) |
| `globalVolume` | `GameObject.FindWithTag("VolumePostVictory")` | Tag à créer dans Project Settings |
| `cm_transitionRoom` | `GameObject.FindWithTag("CameraTransitionRoom")` | Tag à créer — GO dans TRANSITIONROOM prefab |
| `cm_victory` (VictoryUI) | `GameObject.FindWithTag("CameraVictory")` | Tag à créer — GO dans TRANSITIONROOM prefab, HardLookAt player |
| `exitPivot` (DecorExitSequencer) | `GameObject.FindWithTag("DecorExitPivot")` | Tag à créer — sert uniquement à s'auto-exclure (direction = player X) |
| Follow/LookAt caméras | `CinemachineCameraAutoTarget.cs` sur chaque CM | Script à poser sur CM_Victory et CM_TransitionRoom |
| layer Ground | `LayerMask.NameToLayer("Ground")` dans `DisableLevelLights` | Tous les renderers Ground cachés automatiquement |
| `audioSource` | `GetComponent` + `AddComponent` si absent | Même GO |

Les champs **non auto-assignés** (à remplir manuellement par niveau) :
`objectsToHide` (extras en plus du Ground), `manualExclusions`

> **Méthode** : on valide d'abord les petites étapes sûres. Les auto-assigns supplémentaires seront ajoutés au fur et à mesure, une fois leur unicité vérifiée niveau par niveau.

---

## À venir (Phase 2)

- [ ] Animation perso qui entre dans la porte avant le fade
- [ ] Affichage stats dans la TransitionRoom
- [ ] Portes multiples (Restart, secrets…)

---

## Refacto — Déploiement sur les 23 niveaux

### Plan

Créer deux prefabs réutilisables :

**`VictoryManager` prefab**
- GO dédié (hors LevelManager)
- Porte : `PostVictorySequencer` + `DecorExitSequencer`

**`TransitionRoom` prefab**
- GO autonome placé derrière l'EndCurtain
- Contient : `Bouton` + `Door` (DoorBasic + TransitionRoomDoor) + `EnterTrigger` + `EndCurtain`

**Overrides par niveau** (prefab overrides Unity) :
- `VictoryManager` : `goalDoor`, `player`, `exitPivot`, `manualExclusions`, `objectsToHide`, `cm_transitionRoom`, sons
- `TransitionRoom` : position/échelle, matériaux bouton, sons porte

---

### Journal de session — 2026-05-27

#### Ce qui a été fait

**1. `PostVictorySequencer.cs` — Step 1 ✅**
- Supprimé le `GetComponent<LevelManager>()` dans `Step5a_GoalDoorDisappears()`
- Ajouté deux champs sérialisés dans le header "5a — GoalDoor" :
  - `[SerializeField] private GameObject goalDoor` — le GO GoalDoor à détruire
  - `[SerializeField] private PlayerPhysicsMovement player` — pour ShowPlayerMesh + re-enable
- Le composant peut maintenant vivre sur n'importe quel GO (plus besoin d'être colocalisé avec LevelManager)

**2. VictoryManager GO — Step 2 ✅ (en scène, pas encore prefab)**
- Créé un GO "VictoryManager" dans le niveau "It's Show Time"
- Déplacé `PostVictorySequencer` + `DecorExitSequencer` du GO LevelManager vers VictoryManager
- Tous les champs réassignés dans l'Inspector
- Séquence testée et fonctionnelle

**Bug rencontré et corrigé**
- `TransitionRoom` était expulsée par `DecorExitSequencer` (log : `[DecorExit] -> TRANSITIONROOM dir:(-1,0,0)`)
- Cause : `manualExclusions` vidée lors du déménagement du composant
- Fix : ajouter `TransitionRoom` dans `Manual Exclusions` du `DecorExitSequencer`
- ⚠️ À retenir pour le déploiement : **toujours vérifier manualExclusions** quand on installe VictoryManager dans un nouveau niveau

---

---

### Journal de session — 2026-05-27 (suite)

#### Auto-assign — Implémentation complète ✅

**`PostVictorySequencer.cs`**
- Ajout méthode `AutoAssign()` appelée depuis `Awake()`
- Champs auto-assignés : `player`, `goalDoor`, `targetGroupProxy`, `decorExit`, `endCurtain`, `transitionRoomDoor`, `cm_transitionRoom`, `globalVolume` (via tag `VolumePostVictory`), `audioSource`
- `[HideInInspector]` appliqué à tous les champs auto-assignés pour alléger l'Inspector
- Champs toujours visibles : `goalDoor`, `globalVolume`, `objectsToHide`, sons, timings

**`VictoryUI.cs`**
- Auto-assign `cm_victory` via tag `CameraVictory`
- `[HideInInspector]` appliqué à `cm_victory`

**`DecorExitSequencer.cs`**
- Auto-assign `exitPivot` via tag `DecorExitPivot` dans `Awake()`
- `[HideInInspector]` appliqué à `exitPivot`
- Nouvelles valeurs par défaut : `exitDuration = 2f`, `exitDistance = 15f`
- Ajout `[ContextMenu("Debug — Lister les targets DecorExit")]` — debug en Edit Mode sans Play

**`CinemachineCameraAutoTarget.cs`** — nouveau script
- À poser sur `CM_Victory` et `CM_TransitionRoom` dans le prefab
- Auto-assigne `Follow` et `LookAt` vers le joueur au `Awake`

**Tags créés** : `VolumePostVictory`, `CameraTransitionRoom`, `CameraVictory`, `DecorExitPivot`

#### Volume fade-out ✅

**`PostVictorySequencer.cs`**
- Nouveau champ `volumeFadeOutDuration` (1.5s par défaut, 0 = coupure immédiate)
- Coroutine `FadeOutVolume` : lerp `weight` 1→0 sur la durée, puis `SetActive(false)`
- `DisableLevelLights()` appelle la coroutine si durée > 0

#### Direction décor — fix murs ✅

**`DecorExitSequencer.cs`**
- Direction L/R basée sur le **X du joueur** au moment du lancement (position à la GoalDoor)
- Capture `player.transform.position.x` une fois au début de `ExitCoroutine` → `_pivotX`
- Suppression de la dépendance à `exitPivot` pour la direction

---

---

### Journal de session — 2026-05-28

#### Bug : player invisible après wipe (Strange Attractor)

**Symptôme** : joueur jouable mais invisible après le wipe de VictoryUI.

**Cause** : `PlayerVictoryScale` était sur un GO enfant du prefab player (pas sur le root).  
`PostVictorySequencer.Step5a` appelait `player.GetComponent<PlayerVictoryScale>()` → null → `ShowPlayerMesh()` non appelé → mesh resté désactivé depuis `TriggerScale()`.

**Fix** : `GetComponent` → `GetComponentInChildren` — cherche le GO lui-même puis ses enfants, compatible avec tous les niveaux où c'est sur le root.

**⚠️ Piège de log** : le log `[PostVictory] Joueur visible + controle rendu.` s'affiche même si `pvs == null`. Il est positionné *après* le null check, pas dedans. Un log qui s'affiche ne garantit pas que le code dans le `if` a tourné.

#### DoorBasic — AudioSource auto-assign

- Auto-assign via `GameManager.GetComponent<AudioSource>()` (même pattern que `PlayerDetectionFeedback`)
- `[HideInInspector]` appliqué au champ `audioSource`

---

### Étapes restantes

1. [x] Adapter `PostVictorySequencer` — référence `LevelManager` sérialisée
2. [x] Auto-assign — champs sûrs implémentés
3. [x] Volume fade-out progressif
4. [x] Direction décor — fix murs (player X)
5. [ ] **Fix détection GoalDoor** — `StopCycleForVictory()` dans `LevelManager.OnPlayerReachedGoal` — *probablement obsolète (2026-10-09)* : `GoalDoorNew.ReachGoal()` appelle déjà `StopCycle()` au contact et `VictoryUI` appelle `StopCycleForVictory()` ; à confirmer en jeu (plus de tir après avoir touché la porte) puis cocher
6. [x] **Prefab `VictoryManager`** — existe (`Prefabs/TransitionRoom/VictoryManager.prefab`)
7. [x] Prefab `TransitionRoom` — existe (`Prefabs/TransitionRoom/TRANSITIONROOM.prefab`)
8. [ ] Déployer sur les niveaux — **13 niveaux solo équipés au 2026-10-10** (Bowling_001, Flower01, Flower02, Go For a Spin, GoWithTheFlow01/02, HandleHurdles, Ice, It's Show Time, LavaTrain01, StrangeAttractor, TrafficJam_01, WesternCanyon) ; les autres utilisent encore l'ancien flux de fin (pas cassé, juste incohérent)

---

### Journal de session — 2026-10-09 / 2026-10-10 : fin « rideau seul » partout

**Objectif** : sur toutes les victoires, plus d'expulsion du décor à gauche/droite ; seulement le lever de rideau, comme dans It's Show Time.

- **`Skip Decor Exit` coché dans le prefab `VictoryManager`** → hérité par tous les niveaux (Ice et Go For a Spin l'ont aussi en override à vrai : même résultat, mais ils ne suivront pas si on décoche un jour le prefab). Effet : `DecorExitSequencer` ne tourne plus ; le rideau (`EndCurtainRise`, trouvé par composant) monte comme avant ; **la racine de l'objet tagué `Sentinel` monte** (`sentinelRiseDistance` 12 m / `sentinelRiseDuration` 2 s) puis est désactivée.
- **Pourquoi la sentinelle montait dans It's Show Time et pas ailleurs** : `PostVictorySequencer` la trouve par **tag `Sentinel`** puis prend `transform.root`. Seul It's Show Time avait un objet tagué (`CentralLightTest`, sous `LevelEssentiels`) → c'est tout `LevelEssentiels` qui montait.
- **Décision** : taguer **`LevelEssentiels` lui-même** `Sentinel` dans chaque niveau → tout le groupe (sentinelle(s), cercles, volet, StartZone…) monte. Fait dans tous les niveaux équipés sauf **StrangeAttractor** (sentinelle, volet, porte… à la racine de la scène : à ranger sous `LevelEssentiels` puis taguer). ⚠️ Ne jamais ranger sous `LevelEssentiels` un objet nécessaire après la victoire (il est désactivé à la fin de la montée) — `VictoryManager` doit rester ailleurs (racine ou parent `VICTORY`).
- **Ajout code** : les `ConcentricCirclesSpawner` hors du groupe tagué montent aussi (`RiseAndHide`). Probablement redondant une fois StrangeAttractor rangé → nettoyage noté dans `CE_QUI_RESTE_A_FAIRE.md`. (Retiré puis rétabli le 2026-10-11 : la montée de victoire unifiée par un parent « rideau + bloc sentinelle » a été essayée puis abandonnée, trop longue à déployer — voir `PASSAGE_EN_PRODUCTION.md`.)
- **`objectsToHideOnVictory`** et **verrouillage de la vue basse** : voir étapes 1 et 3a du flow détaillé.
- Le tag `Sentinel` ne sert nulle part ailleurs que dans `PostVictorySequencer` et `DecorExitSequencer` (ce dernier ne tourne plus).

### 2026-10-11 : règle du tag Sentinel simplifiée + sécurités

- **Nouvelle règle : tout objet tagué `Sentinel` monte (avec ses enfants), puis est désactivé.** Avant : un seul objet tagué (le premier trouvé) et c'était **sa racine** qui montait — héritage de `DecorExitSequencer`, qui raisonnait en « blocs racines » de la scène. Un objet tagué rangé sous un autre objet tagué ne monte qu'une fois (avec son parent). Là où `LevelEssentiels` (racine) est tagué : comportement inchangé.
- **Piège trouvé (It's Show Time)** : `EndCurtain` rangé sous `LevelEssentiels` tagué → désactivé avec le groupe avant la fin de sa propre montée → `PostVictorySequencer` attendait indéfiniment : pas de caméra TransitionRoom, pas d'extinction du volume / du sol, porte de transition non activée. Corrigé dans la scène (rideau sorti du groupe).
- **Sécurités** : `PostVictorySequencer` ne reste plus bloqué — si le rideau est désactivé pendant sa montée, ou après `maxRiseWait` (10 s), la séquence continue avec un avertissement console. LD Catalog : colonne **Rideau** ⚠ si le rideau est sous un objet tagué ; nouvelle colonne **Cercles** ⚠ si des cercles sont hors des objets tagués (ils ne montent que grâce à la rustine).
- **Réglages de la montée (2026-10-12)**, aucun override dans les scènes → modifier le prefab change tous les niveaux. Objets tagués : prefab `VictoryManager` > `PostVictorySequencer` — `Sentinel Rise Duration` (2 s), `Sentinel Rise Distance` (12 m), **`Sentinel Rise Curve`** (douce par défaut, comme le rideau ; une courbe qui dépasse 1 donne un dépassement) et **`Sentinel Rise Delay`** (0,5 s : départ décalé par rapport au rideau). Rideau : prefab `EndCurtain` > `EndCurtainRise` — `Rise Duration` (2 s), `Rise Curve` ; hauteur = celle du rideau.
- **Rustine des cercles** : **retirée le 2026-10-12**, une fois la colonne Cercles du LD Catalog propre. Règle désormais : des cercles qui doivent monter sont tagués Sentinel ou rangés sous un objet tagué (la colonne Cercles le vérifie).

### 2026-10-12 : layers à cacher + vérification complète dans le LD Catalog

- **`Layers To Hide On Victory`** (`PostVictorySequencer`, section « Fin du VictoryScale ») : au même moment que `objectsToHideOnVictory` (quand le fond de victoire couvre la scène), coupe l'**affichage** (renderers + lumières) de tous les objets des layers cochés **et de leurs enfants** (le layer ne se transmet pas aux enfants : un parent `Obstacle` a souvent ses meshes enfants sur `Default` — corrigé le 2026-10-12) — **pas** les collisions ni les scripts. Usage type : `Obstacle`. Sans risque pour la salle de transition : ses objets `Obstacle` sont les murs de collision `TransitionRoom_Colliders`, déjà invisibles. Avertissement console si on coche `Default`, `Human` ou `UI`.
- **`Layers To Hide`** (section « 5d+ — Après rideau levé », ajouté le 2026-10-12) : même chose **à la fin de la séquence**, au même moment que `Objects To Hide` et l'extinction (Ground déjà automatique). `Objects To Hide` prend lui aussi les enfants (renderers + lumières) depuis le 2026-10-12. **Deux moments** : *sous l'écran de victoire* (`…On Victory`) = ce qui ne doit pas apparaître dans le spectacle final ; *à la fin* = ce qui en fait partie (ex. le sol, sur lequel le joueur se tient pendant la montée du rideau), puis s'en va.
- **LD Catalog, colonne « Fin de niveau »** : ✔ seulement si la séquence peut aller au bout — Skip Decor Exit coché ; Global Volume (assigné ou tagué `VolumePostVictory`) avec **Color Adjustments** dans son profil (sinon pas de flashs ni d'extinction : cause possible de « lumières qui ne s'éteignent pas ») ; caméra Cinemachine taguée `CameraTransitionRoom` ; `TransitionRoomDoor` ; rideau ; au moins un objet tagué Sentinel. ⚠ sinon, avec la liste de ce qui manque dans la bulle.
- **Piège trouvé (Flower01)** : le champ `Global Volume` du VictoryManager **assigné à la main** au volume du niveau (« Global Volume ») au lieu du volume **PostVictory** (tagué `VolumePostVictory`, dans `TRANSITIONROOM`). Une valeur assignée passe avant la recherche par tag → flashs et fondu appliqués au mauvais volume (« les lumières ne s'éteignent pas progressivement »). Le champ était assigné à la main dans 16 scènes (2026-10-12). **Règle : vider le champ (trouvé par le tag) ou y mettre PostVictory.** Le LD Catalog (Fin de niveau) le signale.
