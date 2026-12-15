using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Fondu de l'alpha des materiaux de cet objet et de ses enfants, a appeler depuis un evenement
/// (ex. On Pressed d'un InteractSwitch -> FadeOut, ce qui appelle Unlock -> FadeIn).
/// Materiau transparent requis (ex. URP Unlit en Transparent). Passe par MaterialPropertyBlock :
/// seul cet objet s'efface, les autres qui partagent le materiau ne bougent pas.
/// </summary>
public class MaterialFade : MonoBehaviour
{
    [SerializeField] private float duration = 0.5f;
    [Tooltip("Propriete couleur du materiau (URP Lit / Unlit : _BaseColor ; Shader Graph : la Reference de la propriete)")]
    [SerializeField] private string colorProperty = "_BaseColor";
    [Tooltip("Baisse aussi la couleur d emission (_EmissionColor) : sinon le glow reste visible pendant le fondu")]
    [SerializeField] private bool fadeEmission = true;

    private readonly List<Renderer> renderers = new List<Renderer>();
    private readonly List<Color> baseColors = new List<Color>();
    private readonly List<Color> baseEmissions = new List<Color>(); // alpha 0 = pas d emission sur ce materiau
    private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
    private MaterialPropertyBlock block;
    private int colorId;
    private float current = 1f; // 1 = visible, 0 = invisible
    private Coroutine routine;

    private void Awake()
    {
        block = new MaterialPropertyBlock();
        colorId = Shader.PropertyToID(colorProperty);
        foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
        {
            if (r.sharedMaterial == null || !r.sharedMaterial.HasProperty(colorId)) continue;
            renderers.Add(r);
            baseColors.Add(r.sharedMaterial.GetColor(colorId));
            baseEmissions.Add(r.sharedMaterial.HasProperty(EmissionId) ? r.sharedMaterial.GetColor(EmissionId) : Color.clear);
        }
        if (renderers.Count == 0)
            Debug.LogWarning("[MaterialFade] Aucun materiau avec la propriete " + colorProperty + " sur " + name);
    }

    public void FadeOut() => FadeTo(0f);
    public void FadeIn() => FadeTo(1f);

    private void FadeTo(float target)
    {
        Debug.Log("[MaterialFade] " + (target > 0f ? "FadeIn" : "FadeOut") + " sur " + name + " (" + renderers.Count + " rendu(s) : "
                  + string.Join(", ", renderers.ConvertAll(r => r.name)) + ")", this);
        if (routine != null) StopCoroutine(routine);
        routine = StartCoroutine(FadeCoroutine(target));
    }

    private IEnumerator FadeCoroutine(float target)
    {
        float from = current;
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            Apply(Mathf.Lerp(from, target, t / duration));
            yield return null;
        }
        Apply(target);
        routine = null;
    }

    private void Apply(float factor)
    {
        current = factor;
        for (int i = 0; i < renderers.Count; i++)
        {
            renderers[i].GetPropertyBlock(block);
            Color c = baseColors[i];
            c.a *= factor;
            block.SetColor(colorId, c);
            if (fadeEmission && baseEmissions[i] != Color.clear)
                block.SetColor(EmissionId, baseEmissions[i] * factor);
            renderers[i].SetPropertyBlock(block);
        }
    }
}
