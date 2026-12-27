using System.Collections;
using System.Reflection;

namespace UnityEngine
{
    public sealed class GameObject : Object
    {
        private static readonly Dictionary<string, GameObject> registry = new(StringComparer.Ordinal);
        private static readonly List<GameObject> allObjects = new();
        private static readonly Dictionary<(Type, string), MethodInfo> messageCache = new();
        private readonly List<Component> components = new();
        private Transform transformValue;
        private bool active = true;
        private int layerValue;

        public GameObject()
        {
            name = "GameObject";
            Setup();
            registry[name] = this;
        }

        public GameObject(string name)
        {
            this.name = name;
            Setup();
            registry[name] = this;
        }

        public GameObject(string name, params Type[] components)
        {
            this.name = name;
            Setup();
            registry[name] = this;
            foreach (var type in components)
            {
                AddComponent(type);
            }
        }

        public Transform transform => transformValue;
        public bool activeInHierarchy
        {
            get
            {
                if (!active)
                {
                    return false;
                }

                Transform parent = transform.parent;
                if (parent is null)
                {
                    return true;
                }

                return !parent.IsDestroyedFlag && parent.gameObject is not null && parent.gameObject.activeInHierarchy;
            }
        }
        public int layer { get => layerValue; set => layerValue = value; }

        private void Setup()
        {
            allObjects.Add(this);
            transformValue = new Transform();
            transformValue.Attach(this);
            components.Add(transformValue);
        }

        private void AttachComponent(Component component)
        {
            component.Attach(this);
            components.Add(component);
            if (component is MonoBehaviour && activeInHierarchy && !component.lifecycleAwake)
            {
                component.lifecycleAwake = true;
                InvokeMessage(component, "Awake");
            }
        }

        public T AddComponent<T>() where T : Component
        {
            var component = (T)Activator.CreateInstance(typeof(T));
            AttachComponent(component);
            if (component is AudioListener listener)
            {
                AudioListener.Register(listener);
            }
            return component;
        }

        public Component AddComponent(Type type)
        {
            var component = (Component)Activator.CreateInstance(type);
            AttachComponent(component);
            if (component is AudioListener listener)
            {
                AudioListener.Register(listener);
            }
            return component;
        }

        public T GetComponent<T>()
        {
            foreach (var component in components)
            {
                if (component is T match && !component.IsDestroyedFlag)
                {
                    return match;
                }
            }

            return default;
        }

        public T[] GetComponents<T>()
        {
            var found = new List<T>();
            foreach (var component in components)
            {
                if (component is T match && !component.IsDestroyedFlag)
                {
                    found.Add(match);
                }
            }

            return found.ToArray();
        }

        public void SetActive(bool value)
        {
            active = value;
        }

        public static GameObject Find(string name)
        {
            if (name is null)
            {
                return null;
            }

            return registry.TryGetValue(name, out var gameObject) && !gameObject.IsDestroyedFlag ? gameObject : null;
        }

        internal override void OnDestroyed()
        {
            for (int i = 0; i < components.Count; i++)
            {
                var c = components[i];
                if (c is null)
                {
                    continue;
                }

                if (c is AudioSource src)
                {
                    src.OnDestroyCleanup();
                }

                Destroy(c);
            }

            if (name is not null && registry.TryGetValue(name, out var reg) && ReferenceEquals(reg, this))
            {
                registry.Remove(name);
            }

            allObjects.Remove(this);
        }

        internal GameObject CloneForInstantiate()
        {
            var clone = new GameObject(name)
            {
                layer = layerValue
            };
            foreach (var component in components)
            {
                if (component is Transform || component.IsDestroyedFlag)
                {
                    continue;
                }

                if (component is TMPro.TextMeshPro srcTmp)
                {
                    var tmp = clone.AddComponent<TMPro.TextMeshPro>();
                    tmp.font = srcTmp.font;
                    tmp.text = srcTmp.text;
                    tmp.fontSize = srcTmp.fontSize;
                    tmp.color = srcTmp.color;
                    tmp.EnsureRenderObjects();
                    continue;
                }

                clone.AddComponent(component.GetType());
            }

            clone.GetComponent<TMPro.TextMeshPro>()?.EnsureRenderObjects();
            return clone;
        }

        public static void TickLateUpdate(object exclude)
        {
            var objects = allObjects.ToArray();
            foreach (var gameObject in objects)
            {
                if (gameObject == null)
                {
                    continue;
                }

                var snapshot = gameObject.components.ToArray();
                foreach (var component in snapshot)
                {
                    if (component == null || (exclude is not null && ReferenceEquals(component, exclude)))
                    {
                        continue;
                    }

                    if (component is MonoBehaviour mono && mono.isActiveAndEnabled)
                    {
                        InvokeMessage(component, "LateUpdate");
                    }
                }
            }
        }

        public static void DestroySceneAudioObjects()
        {
            AudioSource.StopAllActive();
            var snapshot = allObjects.ToArray();
            for (int i = 0; i < snapshot.Length; i++)
            {
                var go = snapshot[i];
                if (go is null || go.IsDestroyedFlag)
                {
                    continue;
                }

                string n = go.name ?? "";
                if (string.Equals(n, "MusicAudioSourceDummy", StringComparison.Ordinal) ||
                    n.StartsWith("OneShotSource", StringComparison.Ordinal) ||
                    n.StartsWith("SustainerRootObject_", StringComparison.Ordinal) ||
                    n.StartsWith("SampleSource_", StringComparison.Ordinal))
                {
                    Destroy(go);
                }
            }
        }

        public static GameObject CreateWith(string name, Component component)
        {
            var gameObject = Find(name) ?? new GameObject(name);
            component.Attach(gameObject);
            gameObject.components.Add(component);
            return gameObject;
        }

        public static GameObject CreatePrimitive(PrimitiveType type)
        {
            return new GameObject(type.ToString());
        }

        internal static IEnumerable<Object> EnumerateAllObjects()
        {
            foreach (GameObject gameObject in allObjects.ToArray())
            {
                if (gameObject is null || gameObject.IsDestroyedFlag)
                {
                    continue;
                }

                yield return gameObject;
                foreach (Component component in gameObject.components.ToArray())
                {
                    if (component is not null && !component.IsDestroyedFlag)
                    {
                        yield return component;
                    }
                }
            }
        }

        public static void TickLifecycle(object exclude)
        {
            var objects = allObjects.ToArray();
            foreach (var gameObject in objects)
            {
                if (gameObject is null)
                {
                    continue;
                }

                bool gameObjectGone = gameObject.IsDestroyedFlag;
                var snapshot = gameObject.components.ToArray();
                foreach (var component in snapshot)
                {
                    if (component is null)
                    {
                        continue;
                    }

                    if (gameObjectGone || component.IsDestroyedFlag)
                    {
                        if (!component.lifecycleDestroyed)
                        {
                            component.lifecycleDestroyed = true;
                            InvokeMessage(component, "OnDestroy");
                        }

                        continue;
                    }

                    if (exclude is not null && ReferenceEquals(component, exclude))
                    {
                        continue;
                    }

                    if (component is not MonoBehaviour mono)
                    {
                        continue;
                    }

                    if (!mono.isActiveAndEnabled)
                    {
                        if (component.lifecycleEnabledState)
                        {
                            component.lifecycleEnabledState = false;
                            InvokeMessage(component, "OnDisable");
                        }

                        continue;
                    }

                    if (!component.lifecycleAwake)
                    {
                        component.lifecycleAwake = true;
                        InvokeMessage(component, "Awake");
                    }

                    if (!component.lifecycleEnabledState)
                    {
                        component.lifecycleEnabledState = true;
                        InvokeMessage(component, "OnEnable");
                    }

                    if (!component.lifecycleStarted)
                    {
                        component.lifecycleStarted = true;
                        InvokeMessage(component, "Start");
                    }

                    InvokeMessage(component, "Update");
                }
            }
        }

        private static void InvokeMessage(Component component, string name)
        {
            var key = (component.GetType(), name);
            if (!messageCache.TryGetValue(key, out var method))
            {
                method = component.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
                if (method is not null)
                {
                    var declaring = method.DeclaringType;
                    string assemblyName = declaring?.Assembly.GetName().Name ?? string.Empty;
                    string ns = declaring?.Namespace ?? string.Empty;
                    if (declaring == typeof(MonoBehaviour) || declaring == typeof(Behaviour) || declaring == typeof(Component) || declaring == typeof(Object) || assemblyName.StartsWith("UnityEngine", StringComparison.Ordinal) || ns.StartsWith("UnityEngine", StringComparison.Ordinal))
                    {
                        method = null;
                    }
                }

                messageCache[key] = method;
            }

            if (method is null)
            {
                return;
            }

            try
            {
                method.Invoke(component, null);
            }
            catch (TargetInvocationException exception)
            {
                RimWorld.Engine.Engine.Log.Exception(exception.InnerException ?? exception);
            }
            catch (Exception exception)
            {
                RimWorld.Engine.Engine.Log.Exception(exception);
            }
        }
    }

    public class Component : Object
    {
        private GameObject owner;
        private Transform transformValue;
        internal bool lifecycleAwake;
        internal bool lifecycleStarted;
        internal bool lifecycleEnabledState;
        internal bool lifecycleDestroyed;

        public GameObject gameObject => owner;

        public Transform transform
        {
            get
            {
                if (transformValue is null)
                {
                    transformValue = owner is not null ? owner.transform : new Transform();
                }

                return transformValue;
            }
        }

        public T GetComponent<T>()
        {
            return owner is null ? default : owner.GetComponent<T>();
        }

        internal void Attach(GameObject gameObject)
        {
            owner = gameObject;
            transformValue = gameObject.transform;
        }
    }

    public class Behaviour : Component
    {
        private bool enabledValue = true;

        public bool enabled
        {
            get => enabledValue;
            set
            {
                if (enabledValue != value)
                {
                    enabledValue = value;
                    OnEnabledChanged();
                }
            }
        }

        public bool isActiveAndEnabled => enabledValue && (gameObject?.activeInHierarchy ?? false);

        internal virtual void OnEnabledChanged()
        {
        }
    }

    public class MonoBehaviour : Behaviour
    {
        private static readonly List<IEnumerator> coroutines = new();

        public Coroutine StartCoroutine(IEnumerator routine)
        {
            if (routine is not null)
            {
                coroutines.Add(routine);
            }

            return new Coroutine();
        }

        public void StopCoroutine(IEnumerator routine)
        {
            coroutines.Remove(routine);
        }

        public void StopAllCoroutines()
        {
            coroutines.Clear();
        }

        public static void TickCoroutines()
        {
            for (int i = coroutines.Count - 1; i >= 0; i--)
            {
                bool finished;
                try
                {
                    finished = !coroutines[i].MoveNext();
                }
                catch
                {
                    finished = true;
                }

                if (finished)
                {
                    coroutines.RemoveAt(i);
                }
            }
        }
    }

    public class Transform : Component
    {
        private Vector3 positionValue;
        private Quaternion rotationValue = Quaternion.identity;
        private Vector3 scaleValue = Vector3.one;
        private Transform parentValue;
        private readonly List<Transform> children = new();

        public Vector3 position
        {
            get => parentValue is null ? positionValue : parentValue.localToWorldMatrix.MultiplyPoint3x4(positionValue);
            set => positionValue = parentValue is null ? value : parentValue.worldToLocalMatrix.MultiplyPoint3x4(value);
        }

        public Vector3 localPosition
        {
            get => positionValue;
            set => positionValue = value;
        }

        public Quaternion rotation
        {
            get => parentValue is null ? rotationValue : parentValue.rotation * rotationValue;
            set => rotationValue = parentValue is null ? value : Quaternion.Inverse(parentValue.rotation) * value;
        }

        public Quaternion localRotation
        {
            get => rotationValue;
            set => rotationValue = value;
        }

        public Vector3 localScale
        {
            get => scaleValue;
            set => scaleValue = value;
        }

        public Transform parent
        {
            get => parentValue;
            set => SetParent(value, true);
        }

        public Vector3 forward => rotation * new Vector3(0f, 0f, 1f);
        public Vector3 up => rotation * new Vector3(0f, 1f, 0f);
        public Vector3 right => rotation * new Vector3(1f, 0f, 0f);
        public Matrix4x4 localToWorldMatrix => parentValue is null
            ? Matrix4x4.TRS(positionValue, rotationValue, scaleValue)
            : parentValue.localToWorldMatrix * Matrix4x4.TRS(positionValue, rotationValue, scaleValue);
        public Matrix4x4 worldToLocalMatrix => Matrix4x4.Inverse(localToWorldMatrix);
        public int childCount => children.Count;

        public void SetParent(Transform p)
        {
            SetParent(p, true);
        }

        public void SetParent(Transform p, bool worldPositionStays)
        {
            if (ReferenceEquals(p, this) || IsDescendantOf(p, this))
            {
                throw new ArgumentException("Un transform no puede ser su propio ancestro.", nameof(p));
            }

            Vector3 worldPosition = default;
            Quaternion worldRotation = default;
            Vector3 worldScale = default;
            if (worldPositionStays)
            {
                worldPosition = position;
                worldRotation = rotation;
                worldScale = GetWorldScale();
            }

            if (parentValue is not null)
            {
                parentValue.children.Remove(this);
            }

            parentValue = p;
            if (parentValue is not null && !parentValue.children.Contains(this))
            {
                parentValue.children.Add(this);
            }

            if (!worldPositionStays)
            {
                return;
            }

            positionValue = parentValue is null
                ? worldPosition
                : parentValue.worldToLocalMatrix.MultiplyPoint3x4(worldPosition);
            rotationValue = parentValue is null
                ? worldRotation
                : Quaternion.Inverse(parentValue.rotation) * worldRotation;

            Vector3 parentScale = parentValue is null ? Vector3.one : parentValue.GetWorldScale();
            scaleValue = new Vector3(
                SafeDivide(worldScale.x, parentScale.x),
                SafeDivide(worldScale.y, parentScale.y),
                SafeDivide(worldScale.z, parentScale.z));
        }

        public Transform GetChild(int index)
        {
            return children[index];
        }

        public Transform Find(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return null;
            }

            string[] parts = name.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
            Transform current = this;
            foreach (string part in parts)
            {
                Transform next = null;
                foreach (Transform child in current.children)
                {
                    if (child.gameObject is not null && string.Equals(child.gameObject.name, part, StringComparison.Ordinal))
                    {
                        next = child;
                        break;
                    }
                }

                if (next is null)
                {
                    return null;
                }

                current = next;
            }

            return current;
        }

        internal override void OnDestroyed()
        {
            if (parentValue is not null)
            {
                parentValue.children.Remove(this);
                parentValue = null;
            }

            foreach (Transform child in children)
            {
                if (child is not null)
                {
                    child.parentValue = null;
                }
            }

            children.Clear();
            base.OnDestroyed();
        }

        private static bool IsDescendantOf(Transform candidate, Transform ancestor)
        {
            for (Transform current = candidate; current is not null; current = current.parentValue)
            {
                if (ReferenceEquals(current, ancestor))
                {
                    return true;
                }
            }

            return false;
        }

        private Vector3 GetWorldScale()
        {
            Matrix4x4 matrix = localToWorldMatrix;
            return new Vector3(
                new Vector3(matrix.m00, matrix.m10, matrix.m20).magnitude,
                new Vector3(matrix.m01, matrix.m11, matrix.m21).magnitude,
                new Vector3(matrix.m02, matrix.m12, matrix.m22).magnitude);
        }

        private static float SafeDivide(float value, float divisor)
        {
            return MathF.Abs(divisor) > 1e-8f ? value / divisor : 0f;
        }
    }

}
