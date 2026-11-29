using UnityEngine;

// FEATURE EN SOMMEIL (2026-11-29) : credits de nettoyage, alias "coins" en solo.
// Gain : +1 par cadavre nettoye (CleaningBonusManager.HandleCorpseCleaned).
// Perte a la mort : pieces qui giclent (DeathSequence.SpawnCoins, CoinDeathFX) + barre qui redescend (CreditBarUI).
// Depense : Wheel of Fortune a la victoire s'il reste des credits (LevelManager.LoadWheelOrLevelSelect).
// Plus exploitee (UI retiree, roue inutilisee) : coupee par Enabled ci-dessous. Credits toujours a 0,
// donc pas de pieces a la mort, barre muette, jamais de roue. Remettre Enabled a true pour la reactiver.
// Sans rapport : les pieces du Coin Race multi (CoinPickup, PlayerCoinWallet), qui restent actives.
public class CleaningCreditManager : MonoBehaviour
{
    // static readonly plutot que const : evite les avertissements "code inaccessible" la ou il est teste
    public static readonly bool Enabled = false;

    public static CleaningCreditManager Instance { get; private set; }
    public static event System.Action OnCreditsChanged;
    private int credits = 0;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    public void AddCredit()
    {
        if (!Enabled) return; // feature en sommeil, voir en tete
        credits++;
        Debug.Log("[CleaningCreditManager] Credit ajoute. Total : " + credits);
        OnCreditsChanged?.Invoke();
    }

    public bool SpendCredit()
    {
        if (credits <= 0) return false;
        credits--;
        Debug.Log("[CleaningCreditManager] Credit depense. Total : " + credits);
        OnCreditsChanged?.Invoke();
        return true;
    }

    public int GetCredits() { return credits; }
    public bool HasCredits() { return credits > 0; }

    public void ResetCredits()
    {
        credits = 0;
        Debug.Log("[CleaningCreditManager] Credits remis a zero.");
        OnCreditsChanged?.Invoke();
    }
}