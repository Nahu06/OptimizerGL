namespace UnityEngine
{
    public class Input
    {
        public static bool GetMouseButton(int button)
        {
            return button >= 0 && button < 3 && RimWorld.Engine.InputState.Buttons[button];
        }

        public static bool GetMouseButtonDown(int button)
        {
            return button >= 0 && button < 3 && RimWorld.Engine.InputState.DownEdges[button];
        }

        public static bool GetMouseButtonUp(int button)
        {
            return button >= 0 && button < 3 && RimWorld.Engine.InputState.UpEdges[button];
        }

        public static bool GetKey(KeyCode key)
        {
            return RimWorld.Engine.InputState.Keys.Contains(key.ToString());
        }

        public static bool GetKeyDown(KeyCode key)
        {
            return RimWorld.Engine.InputState.KeyDownEdges.Contains(key.ToString());
        }

        public static bool GetKeyUp(KeyCode key)
        {
            return RimWorld.Engine.InputState.KeyUpEdges.Contains(key.ToString());
        }

        public static Vector3 mousePosition => new Vector3(
            RimWorld.Engine.InputState.MouseX,
            RimWorld.Engine.Engine.ScreenHeight - RimWorld.Engine.InputState.MouseY,
            0f);

        public static bool anyKey => RimWorld.Engine.InputState.Keys.Count > 0;
        public static bool anyKeyDown => RimWorld.Engine.InputState.KeyDownEdges.Count > 0;
        public static float mouseScrollDelta => RimWorld.Engine.InputState.WheelDelta;
    }
}
