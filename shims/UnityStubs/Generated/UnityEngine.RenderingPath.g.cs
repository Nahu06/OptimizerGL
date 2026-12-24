namespace UnityEngine
{
    public enum RenderingPath : int
    {
        DeferredLighting = 2,
        DeferredShading = 3,
        Forward = 1,
        UsePlayerSettings = -1,
        VertexLit = 0
    }
}
