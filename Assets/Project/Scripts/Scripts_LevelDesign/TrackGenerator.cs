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
    [Tooltip("Epaisseur de la dalle (metres). Le dessous est au pivot, la spline court sur le dessus.")]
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
    }

    readonly List<Vector2> corners = new List<Vector2>();
    readonly List<Station> stations = new List<Station>();
    readonly List<Knot> knots = new List<Knot>();

    void OnEnable()
    {
        Rebuild();
    }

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

        float r = BuildCorners();
        BuildStations(r);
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

        MeshCollider mc = GetComponent<MeshCollider>();
        if (mc != null)
        {
            mc.sharedMesh = null; // force la mise a jour du collider
            mc.sharedMesh = generatedMesh;
            RefreshPathfinding(mc);
        }

        WriteSpline();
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
            knots.Add(new Knot { p = t1, tin = -dOut * k });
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
        knots.Add(new Knot { p = p, tin = -dir * (len / 3f) });
    }

    void WriteSpline()
    {
        SplineContainer container = GetComponent<SplineContainer>();
        if (container == null) return;
        Spline spline = container.Spline;
        if (spline == null) return;

        float y = thickness;
        bool same = spline.Count == knots.Count && !spline.Closed;
        for (int i = 0; same && i < knots.Count; i++)
        {
            BezierKnot b = spline[i];
            same = math.distance(b.Position, To3(knots[i].p, y)) < 1e-4f
                && math.distance(b.TangentIn, To3(knots[i].tin, 0f)) < 1e-4f
                && math.distance(b.TangentOut, To3(knots[i].tout, 0f)) < 1e-4f;
        }
        // Inchange : on ne reecrit pas (evite de salir la scene et de relancer ce qui suit la spline)
        if (same) return;

        spline.Clear();
        spline.Closed = false;
        foreach (Knot kn in knots)
            spline.Add(new BezierKnot(To3(kn.p, y), To3(kn.tin, 0f), To3(kn.tout, 0f), quaternion.identity), TangentMode.Broken);
    }

    static float3 To3(Vector2 v, float y) => new float3(v.x, y, v.y);

    // ============================================
    // MESH : dalle extrudee le long des coupes
    // ============================================

    void BuildMesh(Mesh mesh)
    {
        mesh.Clear();
        if (stations.Count < 2) return;

        List<Vector3> verts = new List<Vector3>();
        List<Vector3> normals = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        List<int> tris = new List<int>();
        float h = thickness, hw = width * 0.5f;

        // 8 sommets par coupe : dessus G/D, dessous G/D, tranche gauche haut/bas, tranche droite haut/bas
        foreach (Station st in stations)
        {
            Vector3 l = new Vector3(st.left.x, 0f, st.left.y), r = new Vector3(st.right.x, 0f, st.right.y);
            Vector3 up = Vector3.up * h;
            Vector3 n = new Vector3(st.n.x, 0f, st.n.y);
            Add(verts, normals, uvs, l + up, Vector3.up, new Vector2(-hw, st.u));
            Add(verts, normals, uvs, r + up, Vector3.up, new Vector2(hw, st.u));
            Add(verts, normals, uvs, l, Vector3.down, new Vector2(-hw, st.u));
            Add(verts, normals, uvs, r, Vector3.down, new Vector2(hw, st.u));
            Add(verts, normals, uvs, l + up, -n, new Vector2(st.u, h));
            Add(verts, normals, uvs, l, -n, new Vector2(st.u, 0f));
            Add(verts, normals, uvs, r + up, n, new Vector2(st.u, h));
            Add(verts, normals, uvs, r, n, new Vector2(st.u, 0f));
        }

        for (int i = 0; i < stations.Count - 1; i++)
        {
            Station sa = stations[i], sb = stations[i + 1];
            // Deux coupes confondues (coin vif) : rien entre elles
            if ((sa.left - sb.left).sqrMagnitude < 1e-10f && (sa.right - sb.right).sqrMagnitude < 1e-10f) continue;

            int a = i * 8, b = a + 8;
            Vector3 n = new Vector3(sa.n.x + sb.n.x, 0f, sa.n.y + sb.n.y).normalized;
            Quad(verts, tris, a + 0, b + 0, b + 1, a + 1, Vector3.up);
            Quad(verts, tris, a + 2, a + 3, b + 3, b + 2, Vector3.down);
            Quad(verts, tris, a + 4, a + 5, b + 5, b + 4, -n);
            Quad(verts, tris, a + 6, b + 6, b + 7, a + 7, n);
        }

        Cap(verts, normals, uvs, tris, stations[0], -1f);
        Cap(verts, normals, uvs, tris, stations[stations.Count - 1], 1f);

        mesh.SetVertices(verts);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
    }

    // Bout de la dalle (Depart : vers l'arriere, Arrivee : vers l'avant)
    void Cap(List<Vector3> verts, List<Vector3> normals, List<Vector2> uvs, List<int> tris, Station st, float facing)
    {
        Vector2 d = new Vector2(-st.n.y, st.n.x); // sens de la marche (Right inverse)
        Vector3 n = new Vector3(d.x, 0f, d.y) * facing;
        Vector3 l = new Vector3(st.left.x, 0f, st.left.y), r = new Vector3(st.right.x, 0f, st.right.y);
        Vector3 up = Vector3.up * thickness;
        float hw = width * 0.5f;
        int s = verts.Count;
        Add(verts, normals, uvs, l, n, new Vector2(-hw, 0f));
        Add(verts, normals, uvs, r, n, new Vector2(hw, 0f));
        Add(verts, normals, uvs, r + up, n, new Vector2(hw, thickness));
        Add(verts, normals, uvs, l + up, n, new Vector2(-hw, thickness));
        Quad(verts, tris, s, s + 1, s + 2, s + 3, n);
    }

    static void Add(List<Vector3> verts, List<Vector3> normals, List<Vector2> uvs, Vector3 p, Vector3 n, Vector2 uv)
    {
        verts.Add(p);
        normals.Add(n);
        uvs.Add(uv);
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
