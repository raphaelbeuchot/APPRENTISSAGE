using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Splines;

// Piste parametrique pour plateformes qui suivent une spline (RoamingPlatform) : une dalle (largeur x epaisseur)
// le long d'un trace simple, et la spline du trajet, generee et tenue a jour (ne pas l'editer a la main).
// Une piece = un parcours : la spline va du Depart (pivot du GO, cap +Z local) a l'Arrivee.
// Formes : ligne droite, angle droit, U. Longueurs et rayon mesures sur la ligne du milieu ; les longueurs vont
// jusqu'au coin theorique (croisement des axes), donc changer le rayon ne change pas l'encombrement.
// Rayon 0 = coin vif (le chariot pivote d'un coup dans le coin). Rayon plus petit que la demi-largeur :
// bord interieur en coin vif, bord exterieur arrondi.
// Usage : sur un GO vide ou un Cube, Scale a 1. Glisser ce GO dans le champ Spline de RoamingPlatform.
// Collider decoche : la dalle n'est qu'un support de construction (le MeshCollider est retire).
// Rien n'est cree en enfant : Ctrl+Z sur un reglage suffit a revenir en arriere.
// Comme les autres outils de formes, le mesh n'est pas sauvegarde : il est reconstruit au chargement.
//
// UV0 : en metres. Dessus / dessous : u = travers, v = longueur le long du trace. Tranches : u = longueur, v = hauteur.
// UV1 (4 composantes, pour un shader de contour) : dessus = (travers, demi-largeur, longueur parcourue, longueur totale).
// Distance au bord du dessus = min(y - |x|, z, w - z). Autres faces : valeurs tres loin de tout bord.
[ExecuteAlways]
[RequireComponent(typeof(MeshFilter))]
[RequireComponent(typeof(MeshRenderer))]
[RequireComponent(typeof(SplineContainer))]
public class TrackGenerator : MonoBehaviour
{
    public enum Shape { LigneDroite, AngleDroit, U }
    public enum Turn { Gauche, Droite }

    [Tooltip("Forme generale du trace.")]
    public Shape shape = Shape.LigneDroite;

    [Tooltip("Largeur de la dalle (metres).")]
    [Min(0.1f)] public float width = 2f;
    [Tooltip("Epaisseur de la dalle (metres). La spline court sur le dessus.")]
    [Min(0.01f)] public float thickness = 0.3f;

    [Tooltip("Ligne droite : longueur.")]
    [Min(0.1f)] public float length = 10f;
    [Tooltip("Angle droit : longueur avant le coin. U : branche de depart (jusqu'au fond du U).")]
    [Min(0.1f)] public float length1 = 6f;
    [Tooltip("Angle droit : longueur apres le coin. U : branche d'arrivee (depuis le fond du U).")]
    [Min(0.1f)] public float length2 = 6f;
    [Tooltip("U : distance entre les axes des deux branches. Au moins la largeur.")]
    [Min(0.1f)] public float spacing = 6f;
    [Tooltip("Sens du virage, vu du Depart.")]
    public Turn turn = Turn.Droite;
    [Tooltip("Rayon des virages sur la ligne du milieu. 0 = coin vif. Plafonne aux longueurs (et a la moitie de l'ecartement pour le U).")]
    [Min(0f)] public float radius = 2f;
    [Tooltip("Nombre de segments par virage.")]
    [Range(2, 48)] public int turnSegments = 12;

    [Tooltip("Decoche : pas de collider, la dalle n'est qu'un support de construction LD.")]
    public bool generateCollider = true;

    [Tooltip("Decoche : un seul materiau. Coche : un materiau par partie sur le MeshRenderer, " +
             "element 0 = dessus (surface de roulement), 1 = tranches, dessous et bouts.")]
    public bool separateMaterials = false;

    [Tooltip("Hauteur du dessus de la piste au Depart, en coordonnees monde (Y). Deplacer le GO en hauteur ne change rien : " +
             "la piste reste a ces hauteurs. Les longueurs restent mesurees a plat, l'epaisseur reste verticale.")]
    public float startHeight = 0f;
    [Tooltip("Hauteur du dessus de la piste a l'Arrivee, en coordonnees monde (Y).")]
    public float endHeight = 0f;
    // Premiere construction : hauteurs reprises de la position du GO (dessus = pivot + epaisseur), pour ne rien deplacer.
    [SerializeField, HideInInspector] bool heightsInitialized = false;
    [Tooltip("0 = pente constante sur toute la longueur. 1 = en S : la pente demarre et finit a plat " +
             "(le milieu est alors 1.5 fois plus raide que la pente moyenne). Comme l'adoucissement de Ramp.")]
    [Range(0f, 1f)] public float smoothing = 0f;

    // Pas maxi entre deux coupes sur les lignes droites quand la pente est adoucie (le S doit etre suivi).
    const float slopeStep = 0.5f;

    [System.NonSerialized] Mesh generatedMesh;

    struct Station
    {
        public Vector2 p;      // milieu (x, z)
        public Vector2 left;   // bord gauche
        public Vector2 right;  // bord droit
        public Vector2 n;      // normale de la tranche droite (la gauche est -n)
        public float u;        // distance le long du milieu
    }

    struct Knot
    {
        public Vector2 p, tin, tout;
        public float u;        // distance le long du milieu (a plat)
    }

    readonly List<Vector2> corners = new List<Vector2>();
    readonly List<Station> stations = new List<Station>();
    readonly List<Knot> knots = new List<Knot>();

    void OnEnable()
    {
        Rebuild();
    }

#if UNITY_EDITOR
    // GO deplace dans l'editeur : la piste garde ses hauteurs monde, on la reconstruit.
    void Update()
    {
        if (Application.isPlaying || !transform.hasChanged) return;
        transform.hasChanged = false;
        Rebuild();
    }
#endif

    void OnDestroy()
    {
        if (generatedMesh == null) return;
        if (Application.isPlaying) Destroy(generatedMesh);
        else DestroyImmediate(generatedMesh);
    }

#if UNITY_EDITOR
    void Reset()
    {
        UnityEditor.EditorApplication.delayCall += () =>
        {
            if (this == null) return;
            BoxCollider box = GetComponent<BoxCollider>();
            if (box != null) UnityEditor.Undo.DestroyObjectImmediate(box);
            SyncCollider();
            Rebuild();
        };
    }

    // Toucher aux composants pendant OnValidate provoque des avertissements : on decale d'une frame d'editeur.
    void OnValidate()
    {
        UnityEditor.EditorApplication.delayCall += () =>
        {
            if (this == null) return;
            SyncCollider();
            Rebuild();
        };
    }

    void SyncCollider()
    {
        if (Application.isPlaying) return;
        MeshCollider mc = GetComponent<MeshCollider>();
        if (generateCollider && mc == null) UnityEditor.Undo.AddComponent<MeshCollider>(gameObject);
        else if (!generateCollider && mc != null) UnityEditor.Undo.DestroyObjectImmediate(mc);
    }
#endif

    public void Rebuild()
    {
        MeshFilter mf = GetComponent<MeshFilter>();
        if (mf == null) return;

        if (!heightsInitialized)
        {
            startHeight = endHeight = transform.position.y + thickness;
            heightsInitialized = true;
        }

        float r = BuildCorners();
        BuildStations(r);
        SubdivideForSlope();
        BuildKnots(r);

        // Apres un rechargement du code, la reference est perdue mais le mesh existe encore (DontSave) :
        // on reprend le sien, reconnu a son nom, au lieu d'en creer un de plus.
        string meshName = "TrackGenerator_" + GetInstanceID();
        if (generatedMesh == null && mf.sharedMesh != null && mf.sharedMesh.name == meshName)
            generatedMesh = mf.sharedMesh;
        if (generatedMesh == null)
        {
            generatedMesh = new Mesh();
            generatedMesh.name = meshName;
            generatedMesh.hideFlags = HideFlags.DontSave;
        }
        BuildMesh(generatedMesh);
        mf.sharedMesh = generatedMesh;
        MatchMaterialCount();

        MeshCollider mc = GetComponent<MeshCollider>();
        if (mc != null)
        {
            mc.sharedMesh = null; // force la mise a jour du collider
            mc.sharedMesh = generatedMesh;
            RefreshPathfinding(mc);
        }

        WriteSpline();
    }

    // Autant de materiaux que de sous-meshes : un materiau en trop serait redessine par-dessus le dernier
    // sous-mesh, un materiau manquant laisserait une partie invisible (on recopie alors le dernier present).
    void MatchMaterialCount()
    {
        MeshRenderer mr = GetComponent<MeshRenderer>();
        if (mr == null) return;
        Material[] mats = mr.sharedMaterials;
        int wanted = separateMaterials ? 2 : 1;
        if (mats.Length == wanted || mats.Length == 0) return;

        Material[] fixedMats = new Material[wanted];
        for (int i = 0; i < wanted; i++)
            fixedMats[i] = i < mats.Length ? mats[i] : mats[mats.Length - 1];
        mr.sharedMaterials = fixedMats;
    }

    // Le scan A* du lancement peut passer avant cette reconstruction : on rescanne la zone de la piste.
    void RefreshPathfinding(MeshCollider mc)
    {
        if (!Application.isPlaying || AstarPath.active == null) return;
        Bounds b = mc.bounds;
        b.Expand(1f);
        Pathfinding.GraphUpdateObject guo = new Pathfinding.GraphUpdateObject(b);
        guo.updatePhysics = true;
        AstarPath.active.UpdateGraphs(guo);
    }

    // ============================================
    // TRACE : coins theoriques (x, z), puis rayon effectif
    // ============================================

    float BuildCorners()
    {
        corners.Clear();
        corners.Add(Vector2.zero);
        float side = turn == Turn.Droite ? 1f : -1f;
        float r = 0f;

        switch (shape)
        {
            case Shape.LigneDroite:
                corners.Add(new Vector2(0f, length));
                break;
            case Shape.AngleDroit:
                corners.Add(new Vector2(0f, length1));
                corners.Add(new Vector2(side * length2, length1));
                r = Mathf.Min(radius, length1, length2);
                break;
            case Shape.U:
                float s = Mathf.Max(spacing, width);
                corners.Add(new Vector2(0f, length1));
                corners.Add(new Vector2(side * s, length1));
                corners.Add(new Vector2(side * s, length1 - length2));
                r = Mathf.Min(radius, s * 0.5f, length1, length2);
                break;
        }
        return r;
    }

    static Vector2 Right(Vector2 d) => new Vector2(d.y, -d.x);

    static Vector2 Rotate(Vector2 v, float rad)
    {
        float c = Mathf.Cos(rad), s = Mathf.Sin(rad);
        return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
    }

    // ============================================
    // COUPES le long du milieu (pour le mesh)
    // ============================================

    void BuildStations(float r)
    {
        stations.Clear();
        float hw = width * 0.5f;
        float u = 0f;
        Vector2 last = corners[0];

        Vector2 d0 = (corners[1] - corners[0]).normalized;
        AddStation(corners[0], Right(d0), Right(d0), hw, ref u, ref last);

        for (int i = 1; i < corners.Count - 1; i++)
        {
            Vector2 v = corners[i];
            Vector2 dIn = (v - corners[i - 1]).normalized;
            Vector2 dOut = (corners[i + 1] - v).normalized;
            Vector2 rIn = Right(dIn), rOut = Right(dOut);
            // Onglet a droite : ses projections sur les deux normales valent 1
            Vector2 miter = (rIn + rOut) / (1f + Vector2.Dot(rIn, rOut));
            bool turnRight = (dIn.x * dOut.y - dIn.y * dOut.x) < 0f;

            if (r <= 1e-4f)
            {
                // Coin vif : deux coupes au meme point (normales des deux cotes), bords en onglet
                AddCorner(v, miter, rIn, hw, ref u, ref last);
                AddCorner(v, miter, rOut, hw, ref u, ref last);
                continue;
            }

            float theta = Vector2.Angle(dIn, dOut) * Mathf.Deg2Rad;
            float td = r * Mathf.Tan(theta * 0.5f);
            Vector2 t0 = v - dIn * td;
            Vector2 inward = turnRight ? rIn : -rIn;
            Vector2 center = t0 + inward * r;
            bool collapsed = r <= hw + 1e-4f;
            float sign = turnRight ? -1f : 1f;

            for (int j = 0; j <= turnSegments; j++)
            {
                float phi = sign * theta * j / turnSegments;
                Vector2 p = center + Rotate(t0 - center, phi);
                Vector2 rr = Right(Rotate(dIn, phi));
                Station st = new Station { p = p, n = rr, left = p - rr * hw, right = p + rr * hw };
                // Rayon plus petit que la demi-largeur : le bord interieur reste au croisement des bords droits
                if (collapsed)
                {
                    if (turnRight) st.right = v + miter * hw;
                    else st.left = v - miter * hw;
                }
                Push(st, ref u, ref last);
            }
        }

        Vector2 end = corners[corners.Count - 1];
        Vector2 dEnd = (end - corners[corners.Count - 2]).normalized;
        AddStation(end, Right(dEnd), Right(dEnd), hw, ref u, ref last);
    }

    void AddStation(Vector2 p, Vector2 edgeDir, Vector2 n, float hw, ref float u, ref Vector2 last)
    {
        Push(new Station { p = p, n = n, left = p - edgeDir * hw, right = p + edgeDir * hw }, ref u, ref last);
    }

    void AddCorner(Vector2 v, Vector2 miter, Vector2 n, float hw, ref float u, ref Vector2 last)
    {
        Push(new Station { p = v, n = n, left = v - miter * hw, right = v + miter * hw }, ref u, ref last);
    }

    void Push(Station st, ref float u, ref Vector2 last)
    {
        u += Vector2.Distance(last, st.p);
        last = st.p;
        st.u = u;
        stations.Add(st);
    }

    // Pente adoucie : le S doit etre suivi aussi sur les lignes droites (sinon une seule coupe a chaque bout).
    void SubdivideForSlope()
    {
        if (Mathf.Abs(endHeight - startHeight) < 1e-4f || smoothing < 1e-4f || stations.Count < 2) return;
        List<Station> fine = new List<Station> { stations[0] };
        for (int i = 1; i < stations.Count; i++)
        {
            Station a = stations[i - 1], b = stations[i];
            int steps = Mathf.CeilToInt((b.u - a.u) / slopeStep);
            for (int j = 1; j < steps; j++)
            {
                float t = (float)j / steps;
                fine.Add(new Station
                {
                    p = Vector2.Lerp(a.p, b.p, t),
                    left = Vector2.Lerp(a.left, b.left, t),
                    right = Vector2.Lerp(a.right, b.right, t),
                    n = b.n,
                    u = Mathf.Lerp(a.u, b.u, t)
                });
            }
            fine.Add(b);
        }
        stations.Clear();
        stations.AddRange(fine);
    }

    // ============================================
    // DENIVELE : hauteur (et pente) a la distance u du Depart, sur une longueur totale
    // ============================================

    // Hauteurs monde ramenees dans le repere du GO : dessous de la dalle au Depart, puis montee jusqu'a l'Arrivee.
    float LocalBase() => (startHeight - thickness - transform.position.y) / ScaleY;
    float LocalRise() => (endHeight - startHeight) / ScaleY;
    float ScaleY => Mathf.Abs(transform.lossyScale.y) > 1e-4f ? transform.lossyScale.y : 1f;

    float HeightAt(float u, float total)
    {
        if (total < 1e-4f) return LocalBase();
        float t = Mathf.Clamp01(u / total);
        return LocalBase() + LocalRise() * Mathf.Lerp(t, t * t * (3f - 2f * t), smoothing);
    }

    // Derivee de HeightAt par metre parcouru a plat
    float SlopeAt(float u, float total)
    {
        if (total < 1e-4f) return 0f;
        float t = Mathf.Clamp01(u / total);
        return LocalRise() / total * ((1f - smoothing) + smoothing * 6f * t * (1f - t));
    }

    // ============================================
    // SPLINE du trajet (au milieu du dessus)
    // ============================================

    void BuildKnots(float r)
    {
        knots.Clear();
        knots.Add(new Knot { p = corners[0] });

        for (int i = 1; i < corners.Count - 1; i++)
        {
            Vector2 v = corners[i];
            Vector2 dIn = (v - corners[i - 1]).normalized;
            Vector2 dOut = (corners[i + 1] - v).normalized;

            if (r <= 1e-4f)
            {
                StraightTo(v, dIn);
                continue;
            }

            float theta = Vector2.Angle(dIn, dOut) * Mathf.Deg2Rad;
            float td = r * Mathf.Tan(theta * 0.5f);
            Vector2 t0 = v - dIn * td, t1 = v + dOut * td;
            // Arc en une courbe de Bezier : poignees de 4/3 tan(theta/4) r (ecart au cercle negligeable)
            float k = 4f / 3f * Mathf.Tan(theta * 0.25f) * r;

            StraightTo(t0, dIn);
            Knot a = knots[knots.Count - 1];
            a.tout = dIn * k;
            knots[knots.Count - 1] = a;
            knots.Add(new Knot { p = t1, tin = -dOut * k, u = a.u + r * theta });
        }

        Vector2 end = corners[corners.Count - 1];
        StraightTo(end, (end - corners[corners.Count - 2]).normalized);
    }

    // Ligne droite du dernier noeud jusqu'a p (poignees au tiers). Longueur nulle : rien a ajouter.
    void StraightTo(Vector2 p, Vector2 dir)
    {
        Knot a = knots[knots.Count - 1];
        float len = Vector2.Distance(a.p, p);
        if (len < 1e-4f) return;
        a.tout = dir * (len / 3f);
        knots[knots.Count - 1] = a;
        knots.Add(new Knot { p = p, tin = -dir * (len / 3f), u = a.u + len });
    }

    void WriteSpline()
    {
        SplineContainer container = GetComponent<SplineContainer>();
        if (container == null) return;
        Spline spline = container.Spline;
        if (spline == null) return;

        // Hauteur de chaque noeud sur le dessus de la dalle ; poignees inclinees selon la pente au noeud
        // (une cubique par troncon : exacte pour la pente constante comme pour le S sur les lignes droites).
        float total = knots[knots.Count - 1].u;
        int count = knots.Count;
        float3[] pos = new float3[count], tin = new float3[count], tout = new float3[count];
        for (int i = 0; i < count; i++)
        {
            Knot kn = knots[i];
            float slope = SlopeAt(kn.u, total);
            pos[i] = To3(kn.p, thickness + HeightAt(kn.u, total));
            tin[i] = To3(kn.tin, -kn.tin.magnitude * slope);
            tout[i] = To3(kn.tout, kn.tout.magnitude * slope);
        }

        bool same = spline.Count == count && !spline.Closed;
        for (int i = 0; same && i < count; i++)
        {
            BezierKnot b = spline[i];
            same = math.distance(b.Position, pos[i]) < 1e-4f
                && math.distance(b.TangentIn, tin[i]) < 1e-4f
                && math.distance(b.TangentOut, tout[i]) < 1e-4f;
        }
        // Inchange : on ne reecrit pas (evite de salir la scene et de relancer ce qui suit la spline)
        if (same) return;

        spline.Clear();
        spline.Closed = false;
        for (int i = 0; i < count; i++)
            spline.Add(new BezierKnot(pos[i], tin[i], tout[i], quaternion.identity), TangentMode.Broken);
    }

    static float3 To3(Vector2 v, float y) => new float3(v.x, y, v.y);

    // ============================================
    // MESH : dalle extrudee le long des coupes
    // ============================================

    readonly List<Vector4> uv1s = new List<Vector4>();

    void BuildMesh(Mesh mesh)
    {
        mesh.Clear();
        if (stations.Count < 2) return;

        List<Vector3> verts = new List<Vector3>();
        List<Vector3> normals = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        uv1s.Clear();
        List<int> tris = new List<int>();      // dessus
        List<int> edgeTris = new List<int>();  // tranches, dessous, bouts
        float h = thickness, hw = width * 0.5f;
        float total = stations[stations.Count - 1].u;

        // 8 sommets par coupe : dessus G/D, dessous G/D, tranche gauche haut/bas, tranche droite haut/bas.
        // Denivele : toute la coupe monte de HeightAt ; dessus et dessous penchent avec la pente, les tranches restent verticales.
        foreach (Station st in stations)
        {
            Vector3 lift = Vector3.up * HeightAt(st.u, total);
            Vector3 l = new Vector3(st.left.x, 0f, st.left.y) + lift, r = new Vector3(st.right.x, 0f, st.right.y) + lift;
            Vector3 up = Vector3.up * h;
            Vector3 n = new Vector3(st.n.x, 0f, st.n.y);
            Vector3 dir = new Vector3(-st.n.y, 0f, st.n.x);
            Vector3 topN = (Vector3.up - dir * SlopeAt(st.u, total)).normalized;
            Add(verts, normals, uvs, l + up, topN, new Vector2(-hw, st.u), new Vector4(-hw, hw, st.u, total));
            Add(verts, normals, uvs, r + up, topN, new Vector2(hw, st.u), new Vector4(hw, hw, st.u, total));
            Add(verts, normals, uvs, l, -topN, new Vector2(-hw, st.u), Far);
            Add(verts, normals, uvs, r, -topN, new Vector2(hw, st.u), Far);
            Add(verts, normals, uvs, l + up, -n, new Vector2(st.u, h), Far);
            Add(verts, normals, uvs, l, -n, new Vector2(st.u, 0f), Far);
            Add(verts, normals, uvs, r + up, n, new Vector2(st.u, h), Far);
            Add(verts, normals, uvs, r, n, new Vector2(st.u, 0f), Far);
        }

        for (int i = 0; i < stations.Count - 1; i++)
        {
            Station sa = stations[i], sb = stations[i + 1];
            // Deux coupes confondues (coin vif) : rien entre elles
            if ((sa.left - sb.left).sqrMagnitude < 1e-10f && (sa.right - sb.right).sqrMagnitude < 1e-10f) continue;

            int a = i * 8, b = a + 8;
            Vector3 n = new Vector3(sa.n.x + sb.n.x, 0f, sa.n.y + sb.n.y).normalized;
            Quad(verts, tris, a + 0, b + 0, b + 1, a + 1, Vector3.up);
            Quad(verts, edgeTris, a + 2, a + 3, b + 3, b + 2, Vector3.down);
            Quad(verts, edgeTris, a + 4, a + 5, b + 5, b + 4, -n);
            Quad(verts, edgeTris, a + 6, b + 6, b + 7, a + 7, n);
        }

        Cap(verts, normals, uvs, edgeTris, stations[0], -1f);
        Cap(verts, normals, uvs, edgeTris, stations[stations.Count - 1], 1f);

        mesh.SetVertices(verts);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.SetUVs(1, uv1s);
        if (separateMaterials)
        {
            mesh.subMeshCount = 2;
            mesh.SetTriangles(tris, 0);
            mesh.SetTriangles(edgeTris, 1);
        }
        else
        {
            mesh.subMeshCount = 1;
            tris.AddRange(edgeTris);
            mesh.SetTriangles(tris, 0);
        }
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
    }

    // Bout de la dalle (Depart : vers l'arriere, Arrivee : vers l'avant)
    void Cap(List<Vector3> verts, List<Vector3> normals, List<Vector2> uvs, List<int> tris, Station st, float facing)
    {
        Vector2 d = new Vector2(-st.n.y, st.n.x); // sens de la marche (Right inverse)
        Vector3 n = new Vector3(d.x, 0f, d.y) * facing;
        Vector3 lift = Vector3.up * HeightAt(st.u, stations[stations.Count - 1].u);
        Vector3 l = new Vector3(st.left.x, 0f, st.left.y) + lift, r = new Vector3(st.right.x, 0f, st.right.y) + lift;
        Vector3 up = Vector3.up * thickness;
        float hw = width * 0.5f;
        int s = verts.Count;
        Add(verts, normals, uvs, l, n, new Vector2(-hw, 0f), Far);
        Add(verts, normals, uvs, r, n, new Vector2(hw, 0f), Far);
        Add(verts, normals, uvs, r + up, n, new Vector2(hw, thickness), Far);
        Add(verts, normals, uvs, l + up, n, new Vector2(-hw, thickness), Far);
        Quad(verts, tris, s, s + 1, s + 2, s + 3, n);
    }

    // UV1 des faces autres que le dessus : tres loin de tout bord, le lisere ne s'y affiche pas
    static readonly Vector4 Far = new Vector4(0f, 1000f, 1000f, 2000f);

    void Add(List<Vector3> verts, List<Vector3> normals, List<Vector2> uvs, Vector3 p, Vector3 n, Vector2 uv, Vector4 uv1)
    {
        verts.Add(p);
        normals.Add(n);
        uvs.Add(uv);
        uv1s.Add(uv1);
    }

    // Quad p0-p1-p2-p3, retourne si besoin pour faire face a la normale attendue
    static void Quad(List<Vector3> verts, List<int> tris, int p0, int p1, int p2, int p3, Vector3 expected)
    {
        Vector3 face = Vector3.Cross(verts[p1] - verts[p0], verts[p2] - verts[p0]);
        if (face.sqrMagnitude < 1e-12f) face = Vector3.Cross(verts[p2] - verts[p0], verts[p3] - verts[p0]);
        if (Vector3.Dot(face, expected) >= 0f)
        {
            tris.Add(p0); tris.Add(p1); tris.Add(p2);
            tris.Add(p0); tris.Add(p2); tris.Add(p3);
        }
        else
        {
            tris.Add(p0); tris.Add(p2); tris.Add(p1);
            tris.Add(p0); tris.Add(p3); tris.Add(p2);
        }
    }
}
