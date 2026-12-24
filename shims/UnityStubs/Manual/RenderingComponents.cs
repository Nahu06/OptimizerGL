namespace UnityEngine
{
    public class Renderer : Component
    {
        public Material[] sharedMaterials { get; set; } = Array.Empty<Material>();

        public Material sharedMaterial
        {
            get => sharedMaterials.Length > 0 ? sharedMaterials[0] : null;
            set => sharedMaterials = value is null ? Array.Empty<Material>() : new[] { value };
        }
    }

    public class MeshRenderer : Renderer
    {
    }

    public class MeshFilter : Component
    {
        public Mesh sharedMesh { get; set; }
        public Mesh mesh
        {
            get => sharedMesh;
            set => sharedMesh = value;
        }
    }
}

namespace UnityEngine.UI
{
    public abstract class Graphic : EventSystems.UIBehaviour
    {
        public Color color { get; set; } = Color.white;
    }
}
