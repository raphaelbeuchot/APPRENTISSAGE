using UnityEngine;

/// <summary>
/// Allume / eteint un reglage Float d'un shader sur CE renderer seulement (MaterialPropertyBlock) :
/// le materiau reste partage, les autres objets ne bougent pas.
/// TurnOn() / TurnOff() a appeler depuis un UnityEvent (ex. On Pressed d'un InteractSwitch).
/// Le nom est la Reference de la propriete dans le Shader Graph (ex. _Allume), pas son nom affiche.
/// </summary>
[RequireComponent(typeof(Renderer))]
public class MaterialFloatSwitch : MonoBehaviour
{
    [Tooltip("Reference de la propriete Float dans le Shader Graph (ex. _Allume)")]
    [SerializeField] private string propertyName = "_Allume";
    [SerializeField] private float offValue = 0f;
    [SerializeField] private float onValue = 1f;
    [Tooltip("Coche : allume des le depart")]
    [SerializeField] private bool startOn = false;
    [Tooltip("Secondes pour passer d'une valeur a l'autre (0 = instantane)")]
    [SerializeField] private float duration = 0f;

    private Renderer rend;
    private MaterialPropertyBlock block;
    private float current;
    private Coroutine running;

    void Awake()
    {
        rend = GetComponent<Renderer>();
        block = new MaterialPropertyBlock();
        Apply(startOn ? onValue : offValue);
    }

    public void TurnOn() => GoTo(onValue);
    public void TurnOff() => GoTo(offValue);

    private void GoTo(float target)
    {
        if (running != null) StopCoroutine(running);
        running = null;
        if (duration <= 0f || !isActiveAndEnabled) { Apply(target); return; }
        running = StartCoroutine(Animate(target));
    }

    private System.Collections.IEnumerator Animate(float target)
    {
        float from = current;
        // Vitesse constante : un trajet partiel prend une part de la duree
        float span = Mathf.Abs(onValue - offValue);
        float time = span > 0f ? duration * Mathf.Abs(target - from) / span : 0f;
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            Apply(Mathf.Lerp(from, target, t / time));
            yield return null;
        }
        Apply(target);
        running = null;
    }

    private void Apply(float value)
    {
        current = value;
        if (rend == null) return;
        rend.GetPropertyBlock(block);
        block.SetFloat(propertyName, value);
        rend.SetPropertyBlock(block);
    }
}
