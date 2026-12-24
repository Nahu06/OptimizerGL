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
        public bool activeInHierarchy => active;
        public int layer { get => layerValue; set => layerValue = value; }

        private void Setup()
        {
            allObjects.Add(this);
            transformValue = new Transform();
            transformValue.Attach(this);
            components.Add(transformValue);
        }

        public T AddComponent<T>() where T : Component, new()
        {
            var component = new T();
            component.Attach(this);
            components.Add(component);
            if (component is AudioListener listener)
            {
                AudioListener.Register(listener);
            }
            return component;
        }

        public Component AddComponent(Type type)
        {
            var component = (Component)Activator.CreateInstance(type);
            component.Attach(this);
            components.Add(component);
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

        public static void TickLifecycle(object exclude)
        {
            var objects = allObjects.ToArray();
            foreach (var gameObject in objects)
            {
                bool gameObjectGone = gameObject == null;
                var snapshot = gameObject.components.ToArray();
                foreach (var component in snapshot)
                {
                    if (component == null || gameObjectGone)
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

        public Vector3 position
        {
            get => parentValue is null ? positionValue : parentValue.position + positionValue;
            set => positionValue = parentValue is null ? value : value - parentValue.position;
        }

        public Vector3 localPosition
        {
            get => positionValue;
            set => positionValue = value;
        }

        public Quaternion rotation
        {
            get => rotationValue;
            set => rotationValue = value;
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
            set => parentValue = value;
        }

        public Vector3 forward => rotation * new Vector3(0f, 0f, 1f);
        public Vector3 up => rotation * new Vector3(0f, 1f, 0f);
        public Vector3 right => rotation * new Vector3(1f, 0f, 0f);
        public Matrix4x4 localToWorldMatrix => parentValue is null
            ? Matrix4x4.TRS(positionValue, rotationValue, scaleValue)
            : parentValue.localToWorldMatrix * Matrix4x4.TRS(positionValue, rotationValue, scaleValue);
        public Matrix4x4 worldToLocalMatrix => Matrix4x4.Inverse(localToWorldMatrix);
        public int childCount => 0;

        public void SetParent(Transform p)
        {
            parentValue = p;
        }

        public void SetParent(Transform p, bool worldPositionStays)
        {
            parentValue = p;
        }

        public Transform GetChild(int index)
        {
            return null;
        }

        public Transform Find(string name)
        {
            return null;
        }
    }
}
