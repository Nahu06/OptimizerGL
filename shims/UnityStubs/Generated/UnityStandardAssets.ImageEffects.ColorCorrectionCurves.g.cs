namespace UnityStandardAssets.ImageEffects
{
    public unsafe class ColorCorrectionCurves : global::UnityStandardAssets.ImageEffects.PostEffectsBase
    {
        public global::UnityEngine.AnimationCurve redChannel;
        public global::UnityEngine.AnimationCurve greenChannel;
        public global::UnityEngine.AnimationCurve blueChannel;
        public global::System.Boolean useDepthCorrection;
        public global::UnityEngine.AnimationCurve zCurve;
        public global::UnityEngine.AnimationCurve depthRedChannel;
        public global::UnityEngine.AnimationCurve depthGreenChannel;
        public global::UnityEngine.AnimationCurve depthBlueChannel;
        public global::System.Single saturation;
        public global::System.Boolean selectiveCc;
        public global::UnityEngine.Color selectiveFromColor;
        public global::UnityEngine.Color selectiveToColor;
        public global::UnityStandardAssets.ImageEffects.ColorCorrectionCurves.ColorCorrectionMode mode;
        public global::System.Boolean updateTextures;
        public global::UnityEngine.Shader colorCorrectionCurvesShader;
        public global::UnityEngine.Shader simpleColorCorrectionCurvesShader;
        public global::UnityEngine.Shader colorCorrectionSelectiveShader;
        public ColorCorrectionCurves() { }
        public enum ColorCorrectionMode : int
        {
            Simple = 0,
            Advanced = 1
        }
    }
}
