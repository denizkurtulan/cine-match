using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Match3.EditorTools
{
    /// <summary>
    /// Puts the Game view on a 1080×2340 portrait resolution. Unity has no public API for this, so it goes through
    /// internal types by reflection; if a Unity version changes them, it logs a hint and does nothing.
    /// </summary>
    public static class GameViewSize
    {
        private const int Width = 1080, Height = 2340;
        private const string Label = "Match3 Portrait";

        /// <summary>
        /// Test runs started from the command line (tools/run-tests.sh) get the portrait Game view too, whatever layout the
        /// editor last saved: the layout file can be lost (an editor stopped mid-run), and the layout tests measure on a
        /// phone-shaped screen.
        /// </summary>
        [InitializeOnLoadMethod]
        private static void ForTestRuns()
        {
            if (Environment.GetCommandLineArgs().Contains("-runTests")) EditorApplication.delayCall += SetPortrait;
        }

        public static void SetPortrait()
        {
            try
            {
                var asm = typeof(Editor).Assembly;
                var sizesType = asm.GetType("UnityEditor.GameViewSizes");
                var singleton = typeof(ScriptableSingleton<>).MakeGenericType(sizesType);
                var sizes = singleton.GetProperty("instance").GetValue(null);
                var groupType = sizesType.GetProperty("currentGroupType").GetValue(sizes);
                var group = sizesType.GetMethod("GetGroup").Invoke(sizes, new[] { groupType });
                var groupClass = group.GetType();
                var getTotal = groupClass.GetMethod("GetTotalCount");
                var getSize = groupClass.GetMethod("GetGameViewSize");
                var sizeClass = asm.GetType("UnityEditor.GameViewSize");

                var total = (int)getTotal.Invoke(group, null);
                var index = Enumerable.Range(0, total).FirstOrDefault(i =>
                {
                    var s = getSize.Invoke(group, new object[] { i });
                    return (int)sizeClass.GetProperty("width").GetValue(s) == Width && (int)sizeClass.GetProperty("height").GetValue(s) == Height;
                });
                if (index == 0 && total > 0)
                {
                    var typeEnum = asm.GetType("UnityEditor.GameViewSizeType");
                    var ctor = sizeClass.GetConstructor(new[] { typeEnum, typeof(int), typeof(int), typeof(string) });
                    var size = ctor.Invoke(new[] { Enum.Parse(typeEnum, "FixedResolution"), Width, Height, (object)Label });
                    groupClass.GetMethod("AddCustomSize").Invoke(group, new[] { size });
                    index = (int)getTotal.Invoke(group, null) - 1;
                }

                var gameViewType = asm.GetType("UnityEditor.GameView");
                var window = EditorWindow.GetWindow(gameViewType);
                gameViewType.GetMethod("SizeSelectionCallback", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic)
                    ?.Invoke(window, new object[] { index, null });
            }
            catch (Exception e)
            {
                Debug.Log("Match3: Game view could not be set to 1080×2340 automatically (" + e.GetType().Name + "). Pick it in the Game view's resolution menu.");
            }
        }
    }
}
