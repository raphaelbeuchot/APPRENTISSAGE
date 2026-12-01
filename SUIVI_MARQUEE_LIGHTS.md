# Suivi : marquee lights enfoncées dans leur mur

> Note F2 du 2026-12-01 (Ice) : dans tous les niveaux concernés, enfoncer les marquee lights **de moitié dans leur mur de référence**.
> Le shader lui-même est documenté dans `MARQUEE_LIGHTS.md`.

**Clos le 2026-12-01** : tous les niveaux de la démo faits (« je pense que c'est bon partout », utilisateur). Les lignes « à confirmer » ont été cochées sur sa parole, sans vérification niveau par niveau.

Relevé du 2026-12-01, niveaux de la démo uniquement (catalogue, « In Demo »). Compté dans les fichiers de scène :
- **Marquee_8m** : instances du prefab `Prefabs/MarqueLights/Marquee_8m` ;
- **Spawner** : un `MarqueeLightSpawner` (ampoules générées) ;
- **Autre** : quads posés à la main avec le matériau `MarqueeLights` (hors prefab).

Un niveau à 0 partout peut quand même en avoir (copie dépaquetée, autre matériau) : à confirmer en jeu, puis cocher « sans objet ».

| Niveau | Scène | Marquee_8m | Spawner / autre | Fait |
|---|---|---|---|---|
| It's Show Time | `Level_It's Show Time` | 24 | | [x] 2026-12-01 |
| Caution floor slippery | `Level_Ice` | 24 | | [x] 2026-12-01 |
| Go for a Spin | `Level_Go For a Spin` | 24 | | [x] 2026-12-01 |
| Handle Hurdles | `Level_HandleHurdles` | 2 | | [x] 2026-12-01 |
| Strange Attractor | `Level_StrangeAttractor` | 14 | | [x] 2026-12-01 |
| Go with the flow | `Level_GoWithTheFlow01` | 9 | spawner | [x] 2026-12-01 |
| Rush Hour I | `Level_TrafficJam_01` | 0 | spawner + 11 quads `MarqueeLights` | [x] 2026-12-01 |
| Death Row I | `Level_WesternFlow` | 4 | | [x] 2026-12-01 |
| Flower Power I | `Level_Flower03` | 0 | | [x] 2026-12-01 |
| TomaThrow | `Level_TomatoFest_01` | 24 | | [x] 2026-12-01 |
| Lava Train I | `Level_LavaTrain01` | 2 | | [x] 2026-12-01 |
| Lava Train II | `Level_LavaTrain02` | 0 | | [x] 2026-12-01 |
| Trou normand | `Level_TrouNormand` | 0 | | [x] 2026-12-01 |
| Heart goes Broom | `Level_Acid_02` | 0 | | [x] 2026-12-01 |
| AcidFloor I | `Level_Acid_01` | 24 | | [x] 2026-12-01, marquees retirées |
| Flower Power II | `Level_Flower01` | 24 | spawner | [x] 2026-12-01 |
| Pit'em All | `Level_Pit'em All` | 2 | | [x] 2026-12-01 |
| Western Canyon | `Level_WesternCanyon` | 0 | | [x] 2026-12-01 |
| Lava Train III | `Level_LavaTrain03` | 0 | (système retiré au level art du 2026-12-01) | [x] 2026-12-01 |
| Flower Power III | `Level_Flower02` | 26 | spawner | [x] 2026-12-01 |
| Void I | `Level_Casino` | 24 | | [x] 2026-12-01, marquees retirées |
| Rush Hour IV | `Level_TrafficJam_04` | 0 | | [x] 2026-12-01 |

Hors démo mais avec des marquees (pour mémoire) : multi (`Level_Race_Lava`, `Level_Race_Slippery`, `Level_CoinRace_Lava`), `Level_GoWithTheFlow02`, `Level_Manage the Staff`.
