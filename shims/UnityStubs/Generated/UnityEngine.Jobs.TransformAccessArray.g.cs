namespace UnityEngine.Jobs
{
    public unsafe struct TransformAccessArray : System.IDisposable
    {
        private sealed class State
        {
            internal global::UnityEngine.Transform[] Items;
        }

        private State state;

        public TransformAccessArray(global::UnityEngine.Transform[] transforms)
        {
            state = new State
            {
                Items = transforms ?? throw new System.ArgumentNullException(nameof(transforms))
            };
        }

        public int length => state?.Items?.Length ?? 0;

        public TransformAccess this[int index]
        {
            get
            {
                global::UnityEngine.Transform[] items = state?.Items;
                if (items is null)
                {
                    throw new System.InvalidOperationException("TransformAccessArray fue liberado o no está inicializado.");
                }

                return new TransformAccess(items[index]);
            }
        }

        public void Dispose()
        {
            if (state is not null)
            {
                state.Items = null;
            }
        }
    }
}
