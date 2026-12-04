using UnityEngine;
using UnityEngine.InputSystem;

// Etat de la note F2 (PlaytestNotes), toujours compile : les ecrans "n'importe quelle touche" (titre, victoire,
// tutos, fin du boss) et la pause le lisent pour ne pas reagir a F2 ni aux touches tapees dans la note.
// Hors editeur / build de dev / demo, PlaytestNotes n'existe pas : seul l'appui sur F2 est ignore.
public static class PlaytestNotesState
{
    // Mis a jour par PlaytestNotes
    public static bool IsOpen;
    public static int ClosedFrame = -10;

    // Vrai a l'image de l'appui sur F2, pendant toute la saisie, et a l'image qui suit la fermeture
    public static bool BlocksInput
    {
        get
        {
            if (IsOpen) return true;
            if (Time.frameCount <= ClosedFrame + 1) return true;
            return Keyboard.current != null && Keyboard.current.f2Key.wasPressedThisFrame;
        }
    }

    public static bool IsF2(InputControl control)
    {
        return Keyboard.current != null && control == Keyboard.current.f2Key;
    }
}
