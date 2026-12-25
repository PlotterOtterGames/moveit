using UnityEngine;

namespace MoveIt.Shell
{
    /// <summary>The home screen's sheet and letters for the system's own screens over a game (Resources/Home/SystemKit, made by HomeSceneBuilder): loaded the first time one shows.</summary>
    public sealed class SystemKit : ScriptableObject
    {
        public HomeKit kit = new HomeKit();

        static SystemKit _loaded;
        public static HomeKit Kit
        {
            get
            {
                if (_loaded == null) _loaded = Resources.Load<SystemKit>("Home/SystemKit");
                return _loaded != null ? _loaded.kit : null;
            }
        }
    }
}
