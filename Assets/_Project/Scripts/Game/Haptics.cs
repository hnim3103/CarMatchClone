using System.Runtime.InteropServices;

namespace CarMatch.Game {
    public static class Haptics {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")]
        static extern void Vibrate(int ms);
#endif

        public static void Light() {
#if UNITY_WEBGL && !UNITY_EDITOR
            Vibrate(15);
#endif
        }
    }
}
