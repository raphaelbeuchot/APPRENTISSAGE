using UnityEngine;

// Outils de formes (RoundedBlock, Ramp, CurvedWall, BentTube, GearShape, Pyramid, PerforatedWall) : leur mesh n'est
// pas sauvegarde, il est reconstruit au chargement. Le scan A* du lancement peut passer avant (collider encore vide :
// ni sol ni trous vus par les ennemis). Apres chaque reconstruction en jeu, on rescanne donc la zone du collider.
// Si le scan n'a pas encore eu lieu, il verra la forme de toute facon.
public static class ShapePathfinding
{
    public static void Refresh(Collider c)
    {
        if (!Application.isPlaying || c == null || AstarPath.active == null) return;
        Bounds b = c.bounds;
        b.Expand(1f); // une marge pour recalculer aussi les cases du bord
        Pathfinding.GraphUpdateObject guo = new Pathfinding.GraphUpdateObject(b);
        guo.updatePhysics = true;
        AstarPath.active.UpdateGraphs(guo);
    }
}
