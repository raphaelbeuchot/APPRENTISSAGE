using UnityEngine;
using UnityEngine.UI;

// Embleme de la sentinelle pour l'UI (ecran titre) : anneaux concentriques d'ampoules
// + disques concentriques au centre. Dessine directement dans le Canvas (net a toute taille,
// un seul objet). Anneaux construits comme ConcentricCirclesSpawner : un rayon par anneau,
// nombre d'ampoules deduit de l'espacement. En Play, toutes les ampoules pulsent ensemble
// (sinus, comme CycleReactiveRenderer). Apercu direct dans l'editeur.
[RequireComponent(typeof(CanvasRenderer))]
public class SentinelEmblem : MaskableGraphic
{
    [System.Serializable]
    public struct CenterCircle
    {
        [Tooltip("Rayon du disque (pixels)")]
        public float radius;
        public Color color;
    }

    [Header("Anneaux d'ampoules")]
    [Tooltip("Rayon de chaque anneau (pixels) ; la taille du tableau = nombre d'anneaux")]
    [SerializeField] private float[] radii = { 120f, 160f, 200f, 240f };
    [Tooltip("Distance entre deux ampoules sur un anneau (pixels) : le nombre d'ampoules en decoule")]
    [SerializeField] private float bulbSpacing = 12f;
    [Tooltip("Angle de la premiere ampoule (degres)")]
    [SerializeField] private float startAngle = 0f;
    [Tooltip("Rayon d'une ampoule (pixels)")]
    [SerializeField] private float bulbRadius = 4f;

    [Header("Couleur des ampoules")]
    [Tooltip("Couleur au creux du pulse")]
    [SerializeField] private Color bulbDimColor = new Color(0.6f, 0.45f, 0.05f, 1f);
    [Tooltip("Couleur au sommet du pulse (et couleur fixe si le pulse est coupe)")]
    [SerializeField] private Color bulbBrightColor = new Color(1f, 0.9f, 0.2f, 1f);

    [Header("Pulse")]
    [SerializeField] private bool pulse = true;
    [Tooltip("Pulses par seconde")]
    [SerializeField] private float pulseSpeed = 1f;

    [Header("Centre (du plus grand au plus petit, chacun dessine par-dessus le precedent)")]
    [SerializeField] private CenterCircle[] centerCircles =
    {
        new CenterCircle { radius = 90f, color = Color.red },
        new CenterCircle { radius = 60f, color = Color.white },
        new CenterCircle { radius = 30f, color = Color.black },
    };

    [Header("Rendu")]
    [Tooltip("Segments d'une ampoule")]
    [Min(6)] [SerializeField] private int bulbSegments = 12;
    [Tooltip("Segments d'un disque du centre")]
    [Min(12)] [SerializeField] private int discSegments = 64;

    private float pulseT = 1f; // 0 = creux, 1 = sommet

    void Update()
    {
        if (!Application.isPlaying || !pulse) return;

        pulseT = (Mathf.Sin(Time.unscaledTime * pulseSpeed * Mathf.PI * 2f) + 1f) / 2f;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Vector2 center = rectTransform.rect.center;

        // Anneaux d'ampoules
        if (radii != null && bulbSpacing > 0f)
        {
            float t = (Application.isPlaying && pulse) ? pulseT : 1f;
            Color bulbColor = Color.Lerp(bulbDimColor, bulbBrightColor, t);

            for (int r = 0; r < radii.Length; r++)
            {
                float radius = radii[r];
                int count = Mathf.Max(1, Mathf.RoundToInt(2f * Mathf.PI * radius / bulbSpacing));

                for (int i = 0; i < count; i++)
                {
                    float angle = (startAngle + 360f * i / count) * Mathf.Deg2Rad;
                    Vector2 pos = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                    AddDisc(vh, pos, bulbRadius, bulbColor, bulbSegments);
                }
            }
        }

        // Disques du centre
        if (centerCircles != null)
        {
            for (int d = 0; d < centerCircles.Length; d++)
                AddDisc(vh, center, centerCircles[d].radius, centerCircles[d].color, discSegments);
        }
    }

    private void AddDisc(VertexHelper vh, Vector2 pos, float radius, Color c, int segments)
    {
        int start = vh.currentVertCount;

        UIVertex v = UIVertex.simpleVert;
        v.color = c * color;
        v.position = pos;
        vh.AddVert(v);

        for (int s = 0; s < segments; s++)
        {
            float a = (Mathf.PI * 2f * s) / segments;
            v.position = pos + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
            vh.AddVert(v);
        }

        for (int s = 0; s < segments; s++)
        {
            int a = start + 1 + s;
            int b = start + 1 + (s + 1) % segments;
            vh.AddTriangle(start, b, a);
        }
    }
}
