using UnityEngine;
using UnityEngine.Rendering;

// Trous decoupes dans une Image UI, sans shader maison : le shader UI/Default expose deja les reglages stencil.
// - CutterMaterial : invisible (ColorMask 0), ecrit le bit stencil la ou l'Image est dessinee.
// - BackgroundMaterial : ne se dessine que la ou ce bit n'est pas pose.
// Les decoupeurs doivent etre dessines AVANT le fond (plus haut dans la hierarchie du Canvas).
// Bit 128 (le plus haut) : les Mask UI de Unity utilisent les bits du bas, un par niveau d'imbrication.
public static class HoleStencil
{
    private const int Bit = 128;

    private static Material cutter;
    private static Material background;

    public static Material CutterMaterial
    {
        get
        {
            if (cutter == null)
            {
                cutter = Create("HoleStencil_Cutter");
                cutter.SetInt("_StencilComp", (int)CompareFunction.Always);
                cutter.SetInt("_StencilOp", (int)StencilOp.Replace);
                cutter.SetInt("_ColorMask", 0);
                // Sans ca le stencil est ecrit sur tout le quad de l'Image (trou carre) : on jette les texels
                // transparents du sprite pour garder sa forme
                cutter.EnableKeyword("UNITY_UI_ALPHACLIP");
            }
            return cutter;
        }
    }

    public static Material BackgroundMaterial
    {
        get
        {
            if (background == null)
            {
                background = Create("HoleStencil_Background");
                background.SetInt("_StencilComp", (int)CompareFunction.NotEqual);
                background.SetInt("_StencilOp", (int)StencilOp.Keep);
                background.SetInt("_ColorMask", 15);
            }
            return background;
        }
    }

    private static Material Create(string matName)
    {
        Material m = new Material(Shader.Find("UI/Default"));
        m.name = matName;
        m.hideFlags = HideFlags.HideAndDontSave;
        m.SetInt("_Stencil", Bit);
        m.SetInt("_StencilReadMask", Bit);
        m.SetInt("_StencilWriteMask", Bit);
        return m;
    }
}
