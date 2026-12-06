using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace VanhTran.PlatformSdk.Editor
{
    /// <summary>Tools/Platform SDK/Build Window. Pure view: every decision and every read or write lives in OptimizeEngine, PortalChecklist and BuildService.</summary>
    internal sealed partial class PlatformBuildWindow : EditorWindow
    {
        const float RefreshMs = 1000;
        PlatformSdkSettings settings;
        bool busy;

        [MenuItem("Tools/Platform SDK/Build Window", priority = 5)]
        static void Open()
        {
            var window = GetWindow<PlatformBuildWindow>();
            window.titleContent = new GUIContent("Platform Build");
            window.minSize = new Vector2(520, 560);
        }

        void CreateGUI()
        {
            settings = SettingsAsset.GetOrCreate();
            var scroll = new ScrollView();
            scroll.style.paddingTop = scroll.style.paddingLeft = scroll.style.paddingRight = 10;
            var title = new Label("WebGL Build & Package");
            title.style.fontSize = 18;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.marginBottom = 8;
            scroll.Add(title);
            scroll.Add(CreateOptimizeCard());
            scroll.Add(CreatePortalCard());
            scroll.Add(CreateBuildCard());
            rootVisualElement.Add(scroll);
            RefreshAll();
            rootVisualElement.schedule.Execute(RefreshLive).Every((long)RefreshMs);
        }

        void RefreshAll()
        {
            RefreshOptimize(true);
            RefreshPortals();
            RefreshBuildCard();
        }

        void RefreshLive()
        {
            if (busy || EditorApplication.isCompiling)
            {
                return;
            }

            RefreshOptimize(false);
        }
    }
}
