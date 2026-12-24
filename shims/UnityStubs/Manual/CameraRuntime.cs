namespace UnityEngine
{
    public sealed class Camera : Behaviour
    {
        public delegate void CameraCallback(Camera cam);

        public static CameraCallback onPreCull;
        public static CameraCallback onPreRender;
        public static CameraCallback onPostRender;

        private static Camera mainCamera;
        private float aspectValue;
        private RenderTexture bufferTarget;
        private Matrix4x4 cachedLocalToWorldMatrix;
        private Matrix4x4 cachedWorldToCameraMatrix;
        private bool hasCachedWorldToCameraMatrix;
        private Matrix4x4 cachedProjectionMatrix;
        private bool cachedProjectionOrthographic;
        private float cachedProjectionOrthographicSize;
        private float cachedProjectionAspect;
        private float cachedProjectionNearClipPlane;
        private float cachedProjectionFarClipPlane;
        private float cachedProjectionFieldOfView;
        private bool hasCachedProjectionMatrix;

        public static Camera main
        {
            get
            {
                try
                {
                    var gameObject = GameObject.Find("Camera");
                    var camera = gameObject?.GetComponent<Camera>();
                    if (camera is not null)
                    {
                        mainCamera = camera;
                        return camera;
                    }
                }
                catch
                {
                }

                return mainCamera ??= new Camera();
            }
        }

        public bool orthographic { get; set; }
        public float orthographicSize { get; set; } = 5f;
        public float nearClipPlane { get; set; } = 0.3f;
        public float farClipPlane { get; set; } = 1000f;
        public float fieldOfView { get; set; } = 60f;
        public float depth { get; set; }
        public int cullingMask { get; set; } = -1;
        public bool useOcclusionCulling { get; set; } = true;
        public bool allowHDR { get; set; } = true;
        public RenderingPath renderingPath { get; set; }
        public CameraClearFlags clearFlags { get; set; } = CameraClearFlags.Skybox;
        public Color backgroundColor { get; set; } = Color.black;
        public Rect rect { get; set; } = new Rect(0f, 0f, 1f, 1f);
        public RenderTexture targetTexture { get; set; }
        public DepthTextureMode depthTextureMode { get; set; }
        public int pixelWidth => Screen.width;
        public int pixelHeight => Screen.height;

        public float aspect
        {
            get => aspectValue > 0f ? aspectValue : (Screen.height > 0 ? (float)Screen.width / Screen.height : 1.7777778f);
            set => aspectValue = value;
        }

        public Matrix4x4 worldToCameraMatrix
        {
            get
            {
                Transform cameraTransform = transform;
                if (cameraTransform is null)
                {
                    return Matrix4x4.identity;
                }

                Matrix4x4 localToWorld = cameraTransform.localToWorldMatrix;
                if (hasCachedWorldToCameraMatrix && SameMatrix(localToWorld, cachedLocalToWorldMatrix))
                {
                    return cachedWorldToCameraMatrix;
                }

                cachedWorldToCameraMatrix = Matrix4x4.Inverse(localToWorld);
                cachedLocalToWorldMatrix = localToWorld;
                hasCachedWorldToCameraMatrix = true;
                return cachedWorldToCameraMatrix;
            }
        }

        public Matrix4x4 projectionMatrix
        {
            get
            {
                float currentAspect = aspect;
                if (hasCachedProjectionMatrix
                    && cachedProjectionOrthographic == orthographic
                    && cachedProjectionOrthographicSize == orthographicSize
                    && cachedProjectionAspect == currentAspect
                    && cachedProjectionNearClipPlane == nearClipPlane
                    && cachedProjectionFarClipPlane == farClipPlane
                    && cachedProjectionFieldOfView == fieldOfView)
                {
                    return cachedProjectionMatrix;
                }

                var matrix = new Matrix4x4();
                if (orthographic)
                {
                    float size = orthographicSize <= 0f ? 5f : orthographicSize;
                    float orthoNear = nearClipPlane;
                    float orthoFar = farClipPlane;
                    matrix.m00 = 1f / (size * currentAspect);
                    matrix.m11 = 1f / size;
                    matrix.m22 = 2f / (orthoFar - orthoNear);
                    matrix.m23 = -(orthoFar + orthoNear) / (orthoFar - orthoNear);
                    matrix.m33 = 1f;
                }
                else
                {
                    float radians = fieldOfView * 0.5f * Mathf.Deg2Rad;
                    float focal = 1f / MathF.Tan(radians);
                    float near = nearClipPlane;
                    float far = farClipPlane;
                    matrix.m00 = focal / currentAspect;
                    matrix.m11 = focal;
                    matrix.m22 = (far + near) / (far - near);
                    matrix.m32 = 1f;
                    matrix.m23 = -(2f * far * near) / (far - near);
                    matrix.m33 = 0f;
                }

                cachedProjectionMatrix = matrix;
                cachedProjectionOrthographic = orthographic;
                cachedProjectionOrthographicSize = orthographicSize;
                cachedProjectionAspect = currentAspect;
                cachedProjectionNearClipPlane = nearClipPlane;
                cachedProjectionFarClipPlane = farClipPlane;
                cachedProjectionFieldOfView = fieldOfView;
                hasCachedProjectionMatrix = true;
                return matrix;
            }
        }

        private static bool SameMatrix(Matrix4x4 left, Matrix4x4 right)
        {
            return left.m00 == right.m00 && left.m01 == right.m01 && left.m02 == right.m02 && left.m03 == right.m03
                && left.m10 == right.m10 && left.m11 == right.m11 && left.m12 == right.m12 && left.m13 == right.m13
                && left.m20 == right.m20 && left.m21 == right.m21 && left.m22 == right.m22 && left.m23 == right.m23
                && left.m30 == right.m30 && left.m31 == right.m31 && left.m32 == right.m32 && left.m33 == right.m33;
        }

        public Vector3 ViewportToScreenPoint(Vector3 position)
        {
            return new Vector3(position.x * Screen.width, position.y * Screen.height, position.z);
        }

        public Vector3 WorldToViewportPoint(Vector3 position)
        {
            Vector3 screen = WorldToScreenPoint(position);
            return new Vector3(screen.x / Math.Max(1, Screen.width), screen.y / Math.Max(1, Screen.height), screen.z);
        }

        public Vector3 WorldToScreenPoint(Vector3 position)
        {
            Vector3 viewPoint = worldToCameraMatrix.MultiplyPoint3x4(position);
            Matrix4x4 p = projectionMatrix;
            float clipX = p[0] * viewPoint.x + p[4] * viewPoint.y + p[8] * viewPoint.z + p[12];
            float clipY = p[1] * viewPoint.x + p[5] * viewPoint.y + p[9] * viewPoint.z + p[13];
            float clipW = p[3] * viewPoint.x + p[7] * viewPoint.y + p[11] * viewPoint.z + p[15];
            float invW = clipW != 0f ? 1f / clipW : 0f;
            return new Vector3(
                ((clipX * invW) * 0.5f + 0.5f) * Screen.width,
                ((clipY * invW) * 0.5f + 0.5f) * Screen.height,
                viewPoint.z);
        }

        public Ray ScreenPointToRay(Vector3 pos)
        {
            if (transform is null)
            {
                return new Ray(Vector3.zero, new Vector3(0f, -1f, 0f));
            }

            float ndcX = (pos.x / Math.Max(1, Screen.width)) * 2f - 1f;
            float ndcY = (pos.y / Math.Max(1, Screen.height)) * 2f - 1f;
            Vector3 origin;
            Vector3 direction;
            if (orthographic)
            {
                float size = orthographicSize <= 0f ? 5f : orthographicSize;
                origin = transform.position + transform.right * (ndcX * size * aspect) + transform.up * (ndcY * size);
                direction = transform.forward;
            }
            else
            {
                origin = transform.position;
                float tanHalf = MathF.Tan(fieldOfView * 0.5f * Mathf.Deg2Rad);
                Vector3 viewDir = new Vector3(ndcX * tanHalf * aspect, ndcY * tanHalf, 1f);
                direction = transform.rotation * viewDir;
            }

            direction = direction.normalized;
            if (direction.sqrMagnitude < 0.5f)
            {
                direction = new Vector3(0f, 0f, 1f);
            }

            return new Ray(origin, direction);
        }

        public void SetTargetBuffers(RenderBuffer colorBuffer, RenderBuffer depthBuffer)
        {
            bufferTarget = colorBuffer.Owner;
        }

        public void Render()
        {
            RenderTexture target = targetTexture ?? bufferTarget;
            if (target is not null)
            {
                CameraCapture.Render(this, target);
            }
        }

        public void RenderWithShader(Shader shader, string replacementTag)
        {
            Render();
        }

        public void CopyFrom(Camera other)
        {
            if (other is null)
            {
                return;
            }

            orthographic = other.orthographic;
            orthographicSize = other.orthographicSize;
            nearClipPlane = other.nearClipPlane;
            farClipPlane = other.farClipPlane;
            fieldOfView = other.fieldOfView;
            aspectValue = other.aspectValue;
            depth = other.depth;
            cullingMask = other.cullingMask;
            clearFlags = other.clearFlags;
            backgroundColor = other.backgroundColor;
            if (transform is not null && other.transform is not null)
            {
                transform.position = other.transform.position;
                transform.rotation = other.transform.rotation;
            }
        }
    }
}
