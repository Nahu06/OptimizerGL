namespace UnityEngine.Rendering
{
    public enum RenderQueue : int
    {
        AlphaTest = 2450,
        Background = 1000,
        Geometry = 2000,
        GeometryLast = 2500,
        Overlay = 4000,
        Transparent = 3000
    }
}
