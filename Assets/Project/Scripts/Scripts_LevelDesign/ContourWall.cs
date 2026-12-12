using System.Collections.Generic;
using UnityEngine;

// Mur qui suit le contour d'un RoundedBlock (tranche exterieure ou trou) : une section droite (epaisseur x hauteur)
// extrudee le long du tour, en un seul mesh.
// Usage : poser sur un Cube enfant du sol (RoundedBlock pris dans le parent a l'ajout, sinon le glisser dans Source).
// La position du Cube ne compte pas : le mur se place d'apres le bloc. Garder le Scale du Cube a 1.
// Le mur suit le bloc en direct dans l'editeur (taille, rayons, trou...). Le BoxCollider du cube est remplace par
// un MeshCollider ; le layer reste celui du GO.
// Ecartement / Decalage vertical : memes reperes qu'EdgeLights (exterieur = loin du centre ; trou : vers le vide).
// Portes : rectangles au pied du mur, places en metres le long du tour depuis le Depart (sphere jaune + fleche
// dans la scene quand l'objet est selectionne) ; linteau au-dessus si la porte est plus basse que le mur.
// Comme les autres outils de formes, le mesh n'est pas sauvegarde : il est reconstruit au chargement.
//
// UV0 : en metres. Faces interieure / exterieure : u = longueur le long du tour (milieu du mur), v = hauteur.
//       Dessus / dessous : u = longueur, v = travers de l'epaisseur.
[ExecuteAlways]
[RequireComponent(typeof(MeshFilter))]
public class ContourWall : MonoBehaviour
{
    public enum Contour { Exterieur, Trou }

    // Virage au-dela duquel un point du contour est un coin vif (normales separees, arete nette).
    const float coinMin = 30f;
    // Coin tres aigu : allongement maxi de l'onglet.
    const float miterMax = 4f;

    [Header("Source")]
    [Tooltip("Le RoundedBlock dont le mur suit le contour.")]
    public RoundedBlock source;
    [Tooltip("Exterieur = tranche du pourtour ; Trou = tranche du trou (si le bloc est troue).")]
    public Contour contour = Contour.Exterieur;

    [Header("Section (metres)")]
    [Min(0.01f)] public float thickness = 0.2f;
    [Min(0.01f)] public float height = 3f;

    [Header("Position")]
    [Tooltip("Position du milieu du mur depuis le bord : positif vers l'exterieur, negatif vers l'interieur. " +
             "-Epaisseur/2 = mur pose sur le sol, face exterieure au ras du bord. " +
             "Vers l'interieur, garder les rayons des coins du bloc plus grands que la distance au bord.")]
    public float outward = -0.1f;
    [Tooltip("Pied du mur depuis la face haute du bloc : 0 = pose dessus, negatif = descend sur la tranche.")]
    public float heightOffset = 0f;

    [System.Serializable]
    public class Door
    {
        [Tooltip("Milieu de la porte : distance le long du tour depuis le Depart (affiche dans la scene), en metres, " +
                 "au milieu du mur, dans le sens de la fleche.")]
        public float position = 1f;
        [Min(0.01f)] public float width = 1.2f;
        [Tooltip("Hauteur depuis le pied du mur. Egale ou superieure au mur : ouverture sur toute la hauteur.")]
        [Min(0.01f)] public float height = 2.2f;
    }

    [Header("Portes")]
    [Tooltip("Ouvertures rectangulaires au pied du mur. Deux portes qui se chevauchent n'en font qu'une.")]
    public List<Door> doors = new List<Door>();

    [System.NonSerialized] Mesh generatedMesh;
    // Coupes du dernier mur construit (repere du mur), pour les reperes dans la scene.
    [System.NonSerialized] readonly List<Station> lastStations = new List<Station>();
    [System.NonSerialized] Vector3 lastAxis = Vector3.up;
    // Derniere forme construite (repere relatif bloc -> mur + points du contour) : on ne reconstruit que si elle change.
    [System.NonSerialized] readonly List<float> lastSignature = new List<float>();
    readonly List<Vector3> contourPoints = new List<Vector3>();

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
    // Remplace le BoxCollider du cube par un MeshCollider, prend le RoundedBlock du parent.
    void Reset()
    {
        if (source == null && transform.parent != null)
            source = transform.parent.GetComponentInParent<RoundedBlock>();
        UnityEditor.EditorApplication.delayCall += () =>
        {
            if (this == null) return;
            BoxCollider box = GetComponent<BoxCollider>();
            if (box != null) UnityEditor.Undo.DestroyObjectImmediate(box);
            if (GetComponent<MeshCollider>() == null) UnityEditor.Undo.AddComponent<MeshCollider>(gameObject);
            Rebuild();
        };
    }

    void OnValidate()
    {
        UnityEditor.EditorApplication.delayCall += () =>
        {
            if (this != null) Rebuild();
        };
    }

    // Dans l'editeur : suit le bloc (reglages ou position relative changes).
    void Update()
    {
        if (Application.isPlaying) return;
        if (SignatureChanged()) Rebuild();
    }
#endif

    bool SignatureChanged()
    {
        if (source == null) return lastSignature.Count > 0;
        source.GetTopContour(contourPoints, out _, contour == Contour.Trou);
        Matrix4x4 m = transform.worldToLocalMatrix * source.transform.localToWorldMatrix;
        int count = 16 + contourPoints.Count * 3;
        if (lastSignature.Count != count) return true;
        for (int i = 0; i < 16; i++)
            if (!Mathf.Approximately(lastSignature[i], m[i])) return true;
        for (int i = 0; i < contourPoints.Count; i++)
        {
            Vector3 p = contourPoints[i];
            int k = 16 + i * 3;
            if (!Mathf.Approximately(lastSignature[k], p.x) || !Mathf.Approximately(lastSignature[k + 1], p.y) ||
                !Mathf.Approximately(lastSignature[k + 2], p.z)) return true;
        }
        return false;
    }

    void StoreSignature(Matrix4x4 m)
    {
        lastSignature.Clear();
        for (int i = 0; i < 16; i++) lastSignature.Add(m[i]);
        foreach (Vector3 p in contourPoints)
        {
            lastSignature.Add(p.x);
            lastSignature.Add(p.y);
            lastSignature.Add(p.z);
        }
    }

    public void Rebuild()
    {
        MeshFilter mf = GetComponent<MeshFilter>();
        if (mf == null) return;

        // Apres un rechargement du code, la reference est perdue mais le mesh existe encore (DontSave : jamais nettoye
        // par Unity) : on reprend le sien, reconnu a son nom, au lieu d en creer un de plus a chaque rechargement.
        string meshName = "ContourWall_" + GetInstanceID();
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
    }

    // Le scan A* du lancement peut passer avant cette reconstruction (collider encore vide) : on rescanne la zone
    // du mur (meme correctif que RoundedBlock).
    void RefreshPathfinding(MeshCollider mc)
    {
        if (!Application.isPlaying || AstarPath.active == null) return;
        Bounds b = mc.bounds;
        b.Expand(1f);
        Pathfinding.GraphUpdateObject guo = new Pathfinding.GraphUpdateObject(b);
        guo.updatePhysics = true;
        AstarPath.active.UpdateGraphs(guo);
    }

    // ---------------------------------------------------------------- Construction

    // Une coupe du mur a un point du contour : base au bord (repere du mur), direction d'onglet (deja allongee),
    // normale des faces laterales.
    struct Station
    {
        public Vector3 basePoint, miter, normal;
        public float u; // longueur le long du tour, au milieu du mur
    }

    void BuildMesh(Mesh mesh)
    {
        mesh.Clear();
        lastStations.Clear();
        if (source == null)
        {
            lastSignature.Clear();
            return;
        }

        source.GetTopContour(contourPoints, out Vector3 blockAxis, contour == Contour.Trou);
        Matrix4x4 toWall = transform.worldToLocalMatrix * source.transform.localToWorldMatrix;
        StoreSignature(toWall);
        int count = contourPoints.Count;
        if (count < 3) return;

        // Tout se calcule dans le repere du mur (en metres si son Scale est a 1).
        Vector3[] pts = new Vector3[count];
        for (int i = 0; i < count; i++) pts[i] = toWall.MultiplyPoint3x4(contourPoints[i]);
        Vector3 axis = toWall.MultiplyVector(blockAxis).normalized;

        // Sens du tour autour de l'axe : decide de quel cote est l'exterieur (cf. EdgeLights). Trou : inverse.
        Vector3 center = Vector3.zero;
        foreach (Vector3 p in pts) center += p;
        center /= count;
        Vector3 area = Vector3.zero;
        for (int i = 0; i < count; i++) area += Vector3.Cross(pts[i] - center, pts[(i + 1) % count] - center);
        float outSign = Vector3.Dot(area, axis) > 0f ? -1f : 1f;
        if (contour == Contour.Trou && source.hole) outSign = -outSign;

        // Normale exterieure de chaque segment i -> i+1
        Vector3[] segN = new Vector3[count];
        for (int i = 0; i < count; i++)
        {
            Vector3 d = pts[(i + 1) % count] - pts[i];
            Vector3 n = Vector3.Cross(axis, d);
            segN[i] = n.sqrMagnitude > 1e-12f ? n.normalized * outSign : Vector3.zero;
        }

        // Stations : une par point, deux (meme position, normales des deux segments) sur un coin vif.
        // Le tour est referme par une copie du premier point (couture des UV).
        List<Station> stations = new List<Station>();
        float u = 0f;
        Vector3 prevMid = Vector3.zero;
        for (int k = 0; k <= count; k++)
        {
            int i = k % count;
            Vector3 n0 = segN[(i - 1 + count) % count];
            Vector3 n1 = segN[i];
            Vector3 m = n0 + n1;
            m = m.sqrMagnitude > 1e-8f ? m.normalized : n1;
            float c = Vector3.Dot(m, n1);
            Vector3 miter = m * Mathf.Min(miterMax, c > 1e-4f ? 1f / c : miterMax);

            Vector3 mid = pts[i] + miter * outward;
            if (k > 0) u += Vector3.Distance(prevMid, mid);
            prevMid = mid;

            bool sharp = Vector3.Angle(n0, n1) > coinMin;
            Station st = new Station { basePoint = pts[i], miter = miter, u = u };
            if (!sharp)
            {
                st.normal = m;
                stations.Add(st);
                continue;
            }
            // Coin vif : normale du segment d'arrivee puis de depart (sauf aux deux bouts de la couture)
            if (k > 0) { st.normal = n0; stations.Add(st); }
            if (k < count) { st.normal = n1; stations.Add(st); }
        }

        lastStations.Clear();
        lastStations.AddRange(stations);
        lastAxis = axis;

        float ht = Mathf.Max(0.01f, thickness) * 0.5f;
        float h = Mathf.Max(0.01f, height);
        float total = stations[stations.Count - 1].u;
        if (total < 1e-4f) return;

        List<Vector3> verts = new List<Vector3>();
        List<Vector3> normals = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        List<int> tris = new List<int>();
        WallBuilder wb = new WallBuilder
        {
            verts = verts, normals = normals, uvs = uvs, tris = tris, axis = axis,
            dIn = outward - ht, dOut = outward + ht, thick = ht * 2f,
            foot = heightOffset, top = heightOffset + h
        };

        // Bornes des portes le long du tour, ramenees dans [0, total] (une porte a cheval sur le Depart est coupee
        // en deux morceaux). Entre deux bornes, le pied du mur est a hauteur constante.
        List<Vector3> spans = new List<Vector3>(); // x = debut, y = fin, z = hauteur de porte
        List<float> cuts = new List<float> { 0f, total };
        foreach (Door d in doors)
        {
            if (d == null) continue;
            float w = Mathf.Min(Mathf.Max(0.01f, d.width), total);
            float a = Mathf.Repeat(d.position - w * 0.5f, total);
            float b = a + w;
            float dh = Mathf.Max(0.01f, d.height);
            if (b <= total) AddSpan(spans, cuts, a, b, dh);
            else
            {
                AddSpan(spans, cuts, a, total, dh);
                AddSpan(spans, cuts, 0f, b - total, dh);
            }
        }
        cuts.Sort();
        for (int i = cuts.Count - 1; i > 0; i--)
            if (cuts[i] - cuts[i - 1] < 1e-4f) cuts.RemoveAt(i);

        // Pied de chaque intervalle : 0 hors porte, hauteur de la plus haute porte qui le couvre ; >= h : vide.
        int intervals = cuts.Count - 1;
        float[] feet = new float[intervals];
        for (int i = 0; i < intervals; i++)
        {
            float mid = (cuts[i] + cuts[i + 1]) * 0.5f;
            foreach (Vector3 s in spans)
                if (mid > s.x && mid < s.y) feet[i] = Mathf.Max(feet[i], s.z);
            feet[i] = Mathf.Min(feet[i], h);
        }

        for (int i = 0; i < intervals; i++)
        {
            if (feet[i] >= h) continue;
            List<Station> run = new List<Station> { Interpolate(stations, cuts[i]) };
            foreach (Station st in stations)
                if (st.u > cuts[i] + 1e-5f && st.u < cuts[i + 1] - 1e-5f) run.Add(st);
            run.Add(Interpolate(stations, cuts[i + 1]));
            wb.Strip(run, feet[i]);
        }

        // Montants : a chaque borne ou le pied change, la tranche entre les deux pieds, tournee vers le plus haut
        // (vers l'ouverture). Le Depart et l'arrivee sont la meme borne (tour ferme).
        for (int i = 0; i < intervals; i++)
        {
            float before = feet[i];
            float after = feet[(i + 1) % intervals];
            if (Mathf.Abs(before - after) < 1e-4f) continue;
            float cutU = i + 1 < intervals ? cuts[i + 1] : 0f;
            Station st = Interpolate(stations, cutU);
            Vector3 tangent = Tangent(stations, cutU, total);
            wb.Jamb(st, Mathf.Min(before, after), Mathf.Max(before, after), after > before ? tangent : -tangent);
        }

        mesh.SetVertices(verts);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
    }

    static void AddSpan(List<Vector3> spans, List<float> cuts, float a, float b, float h)
    {
        spans.Add(new Vector3(a, b, h));
        cuts.Add(a);
        cuts.Add(b);
    }

    // Coupe a la distance u du Depart, entre les deux coupes qui l'encadrent. La coupe est d'equerre avec ce
    // segment : melanger les onglets des deux bouts la faisait pencher (coins vifs : 45 degres a un bout, -45 a
    // l'autre, droite seulement au milieu du cote), d'ou des portes coupees en biais.
    Station Interpolate(List<Station> stations, float u)
    {
        if (u <= stations[0].u) return stations[0];
        for (int j = 0; j < stations.Count - 1; j++)
        {
            Station a = stations[j], b = stations[j + 1];
            if (u > b.u || b.u - a.u < 1e-6f) continue;
            float t = (u - a.u) / (b.u - a.u);
            Vector3 n = Vector3.Lerp(a.normal, b.normal, t);
            Vector3 miter = Vector3.Lerp(a.miter, b.miter, t);
            Vector3 basePoint = Vector3.Lerp(a.basePoint, b.basePoint, t);

            // Normale exterieure du segment, unitaire : les faces du mur sont paralleles au segment, a la bonne
            // distance (les onglets des bouts sont sur ces memes paralleles), donc un point du milieu decale
            // le long de cette normale tombe pile sur chaque face.
            Vector3 segNormal = Vector3.Cross(lastAxis, b.basePoint - a.basePoint);
            if (segNormal.sqrMagnitude > 1e-12f)
            {
                segNormal.Normalize();
                if (Vector3.Dot(segNormal, a.miter + b.miter) < 0f) segNormal = -segNormal;
                Vector3 mid = basePoint + miter * outward;
                basePoint = mid - segNormal * outward;
                miter = segNormal;
            }

            return new Station
            {
                basePoint = basePoint,
                miter = miter,
                normal = n.sqrMagnitude > 1e-8f ? n.normalized : a.normal,
                u = u
            };
        }
        return stations[stations.Count - 1];
    }

    // Sens du tour a la distance u (tour ferme : on enjambe le Depart).
    Vector3 Tangent(List<Station> stations, float u, float total)
    {
        const float e = 0.01f;
        Vector3 a = MidPoint(Interpolate(stations, Mathf.Repeat(u - e, total)));
        Vector3 b = MidPoint(Interpolate(stations, Mathf.Repeat(u + e, total)));
        Vector3 t = b - a;
        return t.sqrMagnitude > 1e-10f ? t.normalized : Vector3.Cross(stations[0].normal, lastAxis).normalized;
    }

    Vector3 MidPoint(Station st) => st.basePoint + st.miter * outward;

    // Assemble les morceaux du mur dans les listes du mesh.
    class WallBuilder
    {
        public List<Vector3> verts, normals;
        public List<Vector2> uvs;
        public List<int> tris;
        public Vector3 axis;
        public float dIn, dOut, thick, foot, top;

        void Add(Vector3 p, Vector3 n, Vector2 uv)
        {
            verts.Add(p);
            normals.Add(n);
            uvs.Add(uv);
        }

        // Pan de mur le long de coupes successives, du pied (foot + bottom) au haut. 8 sommets par coupe :
        // exterieur bas/haut, interieur bas/haut, dessus int/ext, dessous int/ext.
        public void Strip(List<Station> run, float bottom)
        {
            int start = verts.Count;
            Vector3 up0 = axis * (foot + bottom), up1 = axis * top;
            float h = top - foot;
            foreach (Station st in run)
            {
                Vector3 pIn = st.basePoint + st.miter * dIn, pOut = st.basePoint + st.miter * dOut;
                Add(pOut + up0, st.normal, new Vector2(st.u, bottom));
                Add(pOut + up1, st.normal, new Vector2(st.u, h));
                Add(pIn + up0, -st.normal, new Vector2(st.u, bottom));
                Add(pIn + up1, -st.normal, new Vector2(st.u, h));
                Add(pIn + up1, axis, new Vector2(st.u, 0f));
                Add(pOut + up1, axis, new Vector2(st.u, thick));
                Add(pIn + up0, -axis, new Vector2(st.u, 0f));
                Add(pOut + up0, -axis, new Vector2(st.u, thick));
            }
            for (int j = 0; j < run.Count - 1; j++)
            {
                int a = start + j * 8, b = a + 8;
                for (int f = 0; f < 4; f++)
                {
                    int p0 = a + f * 2, p1 = p0 + 1, q0 = b + f * 2, q1 = q0 + 1;
                    AddQuad(verts, tris, p0, q0, q1, p1, (normals[p0] + normals[q0]).normalized);
                }
            }
        }

        // Montant d'une porte : tranche du mur entre deux hauteurs (depuis le pied), normale n.
        public void Jamb(Station st, float low, float high, Vector3 n)
        {
            int s = verts.Count;
            Vector3 pIn = st.basePoint + st.miter * dIn, pOut = st.basePoint + st.miter * dOut;
            Vector3 lo = axis * (foot + low), hi = axis * (foot + high);
            Add(pIn + lo, n, new Vector2(0f, low));
            Add(pOut + lo, n, new Vector2(thick, low));
            Add(pOut + hi, n, new Vector2(thick, high));
            Add(pIn + hi, n, new Vector2(0f, high));
            AddQuad(verts, tris, s, s + 1, s + 2, s + 3, n);
        }
    }

#if UNITY_EDITOR
    // Depart du tour (fleche = sens de mesure des portes) et numero de chaque porte, en haut du mur.
    void OnDrawGizmosSelected()
    {
        if (lastStations.Count < 2) return;
        float total = lastStations[lastStations.Count - 1].u;
        if (total < 1e-4f) return;
        float h = Mathf.Max(0.01f, height);
        Vector3 lift = lastAxis * (heightOffset + h + 0.15f);

        Vector3 p0 = transform.TransformPoint(MidPoint(lastStations[0]) + lift);
        Vector3 p1 = transform.TransformPoint(MidPoint(Interpolate(lastStations, Mathf.Min(0.6f, total))) + lift);
        Gizmos.color = Color.yellow;
        Gizmos.DrawSphere(p0, 0.08f);
        Gizmos.DrawLine(p0, p1);
        UnityEditor.Handles.Label(p0, "Depart", UnityEditor.EditorStyles.boldLabel);

        for (int i = 0; i < doors.Count; i++)
        {
            if (doors[i] == null) continue;
            float u = Mathf.Repeat(doors[i].position, total);
            Vector3 p = transform.TransformPoint(MidPoint(Interpolate(lastStations, u)) + lift);
            UnityEditor.Handles.Label(p, "Porte " + (i + 1), UnityEditor.EditorStyles.boldLabel);
        }
    }
#endif

    // Orientation decidee d'apres la normale voulue ; quad entre deux stations superposees (coin vif) : aire nulle.
    static void AddQuad(List<Vector3> verts, List<int> tris, int a, int b, int c, int d, Vector3 outward)
    {
        Vector3 cross = Vector3.Cross(verts[b] - verts[a], verts[c] - verts[a]);
        if (cross.sqrMagnitude < 1e-12f)
            cross = Vector3.Cross(verts[c] - verts[a], verts[d] - verts[a]);
        if (Vector3.Dot(cross, outward) < 0f)
        {
            tris.Add(a); tris.Add(c); tris.Add(b);
            tris.Add(a); tris.Add(d); tris.Add(c);
        }
        else
        {
            tris.Add(a); tris.Add(b); tris.Add(c);
            tris.Add(a); tris.Add(c); tris.Add(d);
        }
    }
}
