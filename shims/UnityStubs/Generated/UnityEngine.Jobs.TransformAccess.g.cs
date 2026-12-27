namespace UnityEngine.Jobs
{
    public unsafe struct TransformAccess
    {
        private global::UnityEngine.Transform transform;

        internal TransformAccess(global::UnityEngine.Transform value)
        {
            transform = value;
        }

        private global::UnityEngine.Transform RequiredTransform => transform is null
            ? throw new System.InvalidOperationException("TransformAccess no tiene un transform asociado.")
            : transform;

        public global::UnityEngine.Vector3 position
        {
            get => RequiredTransform.position;
            set => RequiredTransform.position = value;
        }

        public global::UnityEngine.Quaternion rotation
        {
            get => RequiredTransform.rotation;
            set => RequiredTransform.rotation = value;
        }

        public global::UnityEngine.Vector3 localPosition
        {
            get => RequiredTransform.localPosition;
            set => RequiredTransform.localPosition = value;
        }

        public global::UnityEngine.Quaternion localRotation
        {
            get => RequiredTransform.localRotation;
            set => RequiredTransform.localRotation = value;
        }

        public global::UnityEngine.Vector3 localScale
        {
            get => RequiredTransform.localScale;
            set => RequiredTransform.localScale = value;
        }
    }
}
