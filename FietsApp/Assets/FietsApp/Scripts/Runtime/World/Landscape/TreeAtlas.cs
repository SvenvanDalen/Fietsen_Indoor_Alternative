using UnityEngine;

namespace FietsApp
{
    /// <summary>
    /// Indeling van <c>Textures/Bomen/Bomen_Kleur.png</c> (gemaakt met tools/tree_atlas.py; wijzig ze samen): twee
    /// dennentakken met de stam links, twee bladtrossen en twee stukken schors. Rechthoeken in UV's, iets naar binnen
    /// zodat buren niet doorlekken.
    /// </summary>
    static class TreeAtlas
    {
        public static readonly Rect[] FirBranch = { Cell(0, 512, 1024, 512), Cell(0, 0, 1024, 512) };
        public static readonly Rect[] LeafClump = { Cell(1024, 512, 512, 512), Cell(1024, 0, 512, 512) };
        public static readonly Rect FirBark = Cell(1536, 512, 512, 512);
        public static readonly Rect LeafBark = Cell(1536, 0, 512, 512);

        static Rect Cell(float x, float y, float width, float height)
        {
            const float w = 2048f, h = 1024f, inset = 4f;
            return new Rect((x + inset) / w, (y + inset) / h, (width - 2f * inset) / w, (height - 2f * inset) / h);
        }
    }
}
