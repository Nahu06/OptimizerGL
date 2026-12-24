namespace UnityEngine
{
    public static class ColorUtility
    {
        public static string ToHtmlStringRGBA(Color color)
        {
            return $"{ClampByte(color.r):X2}{ClampByte(color.g):X2}{ClampByte(color.b):X2}{ClampByte(color.a):X2}";
        }

        public static string ToHtmlStringRGB(Color color)
        {
            return $"{ClampByte(color.r):X2}{ClampByte(color.g):X2}{ClampByte(color.b):X2}";
        }

        public static bool TryParseHtmlString(string htmlString, out Color color)
        {
            color = Color.white;
            return false;
        }

        private static int ClampByte(float value)
        {
            return Math.Clamp((int)MathF.Round(Mathf.Clamp01(value) * 255f), 0, 255);
        }
    }
}
