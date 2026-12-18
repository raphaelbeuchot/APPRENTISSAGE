# Effets par la profondeur (depth fade) : mémo des possibles

Ouvert le 2026-11-29. Ce doc liste ce qui est techniquement possible avec la profondeur de la scène, pour piocher dedans plus tard. **Ce n'est pas une liste de décisions** : rien n'est tranché, sauf ce qui est marqué fait.

Voir aussi `QUADS_LUMIERE_OMBRE.md` (halos et ombres en quads, réflexion du 2026-11-03, même technique).

## Le principe

Pour chaque pixel d'une surface **transparente**, on compare deux profondeurs :
- celle de la surface elle-même ;
- celle de l'objet opaque déjà dessiné derrière (sol, mur, perso), lue dans la Depth Texture.

La différence dit « combien d'espace il y a entre ma surface et ce qui est derrière, **dans l'axe de la caméra** ». Proche de 0 = contact.

Recette validée le 2026-11-28 (`Motif_Grille_deluxe`, puis `Liquid_Deluxe`) : Scene Depth (Eye) − Screen Position Raw (A), ÷ épaisseur, Saturate, One Minus = 1 au contact.

**Conditions :**
- **Depth Texture** cochée dans `PC_RPAsset` (c'est le cas).
- Matériau en **Transparent** : un opaque écrit lui-même dans la profondeur et se compare à lui-même.
- Les objets transparents ne sont pas dans la Depth Texture : de l'eau derrière de la fumée est ignorée.
- Le shader ne sait rien de la lumière : il ne voit que la caméra et le depth buffer.
- Référence d'une propriété : jamais d'accent (erreur de compilation).

## Ce qui est déjà en place

| Quoi | Où | État |
|---|---|---|
| Liseré au contact d'une grille | `Motif_Grille_deluxe` (grilles du Trou normand, RedLightGrille) | fait (2026-11-28, 1605f2a5) |
| Écume au bord de l'eau + ondulation | `Liquid_Deluxe` sur l'eau de WesternFlow | fait (2026-11-28) ; limite : autour d'un objet immergé, la bande « descend » le long de l'objet au lieu de l'entourer |
| Sillage du joueur dans l'eau | `WaterRipples` (particules, pas de depth fade) | fait (2026-11-29, 14f0352e) |
| Shader « quad doux » (halos, ombres en biais) | `QUADS_LUMIERE_OMBRE.md` | réflexion seulement, rien de construit |

## Catalogue des usages possibles

### Intersections douces (cacher la coupure nette d'un transparent)
- **Particules soft** (fumée, poussière, vapeur) : un quad de fumée qui traverse le sol ne montre plus de ligne. Option « Soft Particles » des shaders de particules URP.
- **Brouillard au sol en nappes** : quads posés bas qui s'estompent au contact du sol et des obstacles.
- **Halos de lampes, flares** posés dans le décor : ne se coupent pas net contre un mur.
- **Ombre de contact en quad (blob shadow)** : voir la section dédiée plus bas.

### Lignes de contact (même famille que l'écume)
- **Bouclier, champ de force, bulle** : liseré lumineux là où la sphère traverse le sol ou un objet.
- **Lave, acide, slime** : liseré incandescent ou croûte au bord.
- **Zone de danger ou de scan** : cylindre ou cube transparent dont on ne voit que les lignes où il coupe le décor ; dessine la zone au sol et sur les murs sans décal.
- **Onde de choc au sol** : anneau qui ne s'allume que là où il touche le décor.
- **Pied des socles** (demande du 2026-12-17, Acid_01, note F2) : dégradé selon la profondeur là où le socle entre dans le sol ou l'acide, pour casser la coupure nette. Fait (utilisateur, 2026-12-18).

### Épaisseur (opacité selon le volume traversé)
- **Eau qui s'assombrit avec la profondeur** : claire près du bord, plus opaque au fond (faisable dans `Liquid_Deluxe` en jouant sur la couleur).
- **Faisceau, cône de projecteur (faux god ray)** : brouillard lumineux, fondu doux contre sol et murs ; le perso qui entre dedans « coupe » le brouillard devant lui et semble éclairé par le faisceau.
- **Volume de brume local** : boîte de brume dans une pièce.
- **Vitre sale, glace épaisse** : teinte plus forte là où l'objet derrière est loin.

### Distance à l'objet derrière
- **Rideau ou brouillard qui révèle** ce qui passe juste derrière (silhouette du perso).

### Ce que ça ne fait pas
- **L'ombre volumique projetée par le perso** dans un faisceau (la colonne sombre derrière lui, côté opposé à la lampe) : il faudrait savoir si chaque point du volume voit la lampe (shadow map + ray marching = vrai volumétrique, natif en HDRP, pas en URP, coûteux).
- Triche possible : un mesh d'ombre (cylindre étiré à l'opposé de la lampe, qui suit le perso) + depth fade pour le fondre dans le décor. La forme ne suit pas la silhouette.

## Ombre sous le perso (blob shadow)

Besoin noté le 2026-11-29 : il manque une ombre sous le perso.

**Fait et clos le 2026-11-29 : blob en Decal Projector** (3b0d3014, 337366f9, puis bruit du bord). Le quad (2f8dac5f) a été abandonné le jour même : il sautait d'un coup du sol au dessus d'une estrade (un seul rayon, un seul plan).
- Script `BlobShadow` sur la racine du prefab Player : pilote un Decal Projector à part (pas un enfant) qui projette vers le bas, tourne avec le perso (lacet), ellipse à l'arrêt / en marche selon `SpeedX` / `SpeedZ` de l'Animator, largeur qui oscille avec les pas (boucle Locomotion / Crouch Locomotion), lissage, World Offset (compense l'angle caméra). Le raycast (Ground + Obstacle) ne sert qu'à la hauteur (rétrécit, pâlit, s'efface au-dessus du vide ou à la mort). Projection et raycast figés en constantes.
- Renderer Feature **Decal** ajoutée à `PC_Renderer`.
- Shader Graph `BlobShadow_Decal` (utilisateur) : Affect BaseColor seul + Angle Fade, dégradé elliptique, couleur, bord irrégulier par Gradient Noise sur la distance au centre.
- Top Margin à 0.02 : au-delà, la boîte assombrit les tibias. Pour les exclure proprement il faudrait les Rendering Layers, déjà utilisés par les lumières (`LightLift`) : écarté.
- `BlobShadow_Provisoire` (shader + matériau) ne sert plus, à supprimer.
- Pas fait : ennemis.

Pistes comparées avant le choix :

Deux familles de solutions, à comparer avant de choisir :

| Piste | Principe | Pour | Contre |
|---|---|---|---|
| **Quad + depth fade** | Un quad sombre (dégradé radial) sous le perso, placé au sol par un raycast vers le bas, shader transparent avec fondu de profondeur | Léger, même famille que l'écume et le « quad doux » ; l'ombre peut rétrécir ou pâlir avec la hauteur (saut, chute) | Plat : sur une marche, une rampe ou un bord de fosse, il flotte ou se coupe (le depth fade adoucit la coupure mais ne le plie pas) |
| **Silhouette écrasée (planar shadow)**, recyclage du reflet de `FloorCharacterReflection` | Mêmes meshes des persos, mais avec une matrice qui les **aplatit** sur le plan du sol (verticalement ou dans le sens d'une lumière) au lieu de les retourner ; dessinés directement dans la scène en noir transparent unlit, stencil pour ne pas assombrir deux fois là où les morceaux se chevauchent ; plan pris sous chaque perso par raycast | Vraie silhouette qui bouge avec l'anim ; pas besoin de toucher aux shaders des sols (contrairement au reflet, qui ne marche que parce que le shader de la glace lit la texture) | Plan unique par perso : déborde dans le vide au bord d'une fosse (correctible en ne gardant que les pixels au contact du sol, via la profondeur) ; vu de loin et de haut, ressemble vite à un blob |
| **Decal Projector URP** | Projection d'une texture d'ombre vers le bas, qui épouse le relief | Suit les marches, rampes, bords ; outil Unity natif | Demande d'ajouter la Renderer Feature « Decal » au renderer ; un peu plus lourd ; à vérifier sur les meshes reconstruits des outils de formes |

Points à décider avec l'utilisateur :
- les vraies ombres temps réel des lumières actuelles : le perso en projette-t-il déjà, et faut-il les garder en plus du blob ?
- l'ombre sous les ennemis aussi, ou le joueur seul ?
- le multi : une ombre par joueur (pas de problème a priori, c'est porté par le prefab Player).
