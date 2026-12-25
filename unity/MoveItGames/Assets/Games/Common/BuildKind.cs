using System.IO;
using UnityEngine;

namespace MoveIt.Games
{
    /// <summary>
    /// Whose build this is: the developer's (the editor and every ordinary build) or a family's (BoxBuild writes Resources/Home/build.txt: "admin", a signed release build "family"). What is
    /// there for making the games (the shelf, PerfLab, the setting compared with the remote's ↑, bodies sent over the network) asks here and isn't there for a family, unless a file
    /// "admin.on" lies beside the app's saves (put there over adb).
    /// </summary>
    public static class BuildKind
    {
        static bool? _admin;

        public static bool IsAdmin
        {
            get
            {
                if (_admin == null)
                {
                    var build = Resources.Load<TextAsset>("Home/build");
                    _admin = Application.isEditor || build != null && build.text.Trim() == "admin" || File.Exists(Path.Combine(Application.persistentDataPath, "admin.on"));
                }
                return _admin.Value;
            }
            set => _admin = value;      // (tests see everything as a family does)
        }

        /// <summary>Asks again what the build says.</summary>
        public static void Forget() => _admin = null;
    }
}
