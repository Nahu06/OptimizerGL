namespace UnityEngine
{
    public unsafe class RectOffset
    {
        public RectOffset()
        {
        }

        public RectOffset(int left, int right, int top, int bottom)
        {
            this.left = left;
            this.right = right;
            this.top = top;
            this.bottom = bottom;
        }

        public int left { get; set; }
        public int right { get; set; }
        public int top { get; set; }
        public int bottom { get; set; }
        public int horizontal => left + right;
        public int vertical => top + bottom;

        public Rect Add(Rect rect)
        {
            return Rect.MinMaxRect(
                rect.xMin - left,
                rect.yMin - top,
                rect.xMax + right,
                rect.yMax + bottom);
        }

        public Rect Remove(Rect rect)
        {
            return Rect.MinMaxRect(
                rect.xMin + left,
                rect.yMin + top,
                rect.xMax - right,
                rect.yMax - bottom);
        }

        public override string ToString()
        {
            return $"RectOffset (l:{left} r:{right} t:{top} b:{bottom})";
        }
    }
}
