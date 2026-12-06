using UnityEditor;
using UnityEngine.UIElements;

namespace VanhTran.PlatformSdk.Editor
{
    internal sealed partial class PlatformBuildWindow
    {
        readonly OptimizeEngine engine = OptimizeEngine.Default;
        VisualElement optimizeBadgeHost;
        VisualElement diffList;
        Button applyButton;
        Button revertButton;
        string shownSignature;

        VisualElement CreateOptimizeCard()
        {
            var card = WindowStyle.Card("Max WebGL optimize", out optimizeBadgeHost);
            card.Add(WindowStyle.Note("Applies every lightest-build setting at once. The list shows what will change; Revert restores the exact previous values.", WindowStyle.Dim));
            diffList = new VisualElement();
            card.Add(diffList);
            var buttons = WindowStyle.Row();
            buttons.style.marginTop = 6;
            applyButton = WindowStyle.Primary("Apply", OnApplyOptimize);
            revertButton = WindowStyle.Secondary("Revert", OnRevertOptimize);
            revertButton.style.marginLeft = 6;
            buttons.Add(applyButton);
            buttons.Add(revertButton);
            card.Add(buttons);
            return card;
        }

        void RefreshOptimize(bool force)
        {
            var status = OptimizeStatus.Of(engine);
            if (!force && status.Signature == shownSignature)
            {
                return;
            }

            shownSignature = status.Signature;
            optimizeBadgeHost.Clear();
            optimizeBadgeHost.Add(WindowStyle.Badge(status.Badge, status.IsOptimized ? WindowStyle.Good : WindowStyle.Warn));
            diffList.Clear();
            foreach (var diff in status.Diffs)
            {
                var row = new VisualElement();
                row.style.marginBottom = 3;
                row.Add(new Label($"{diff.Label}:  {diff.Current}  →  {diff.Target}"));
                row.Add(WindowStyle.Note(diff.Why, WindowStyle.Dim));
                diffList.Add(row);
            }

            applyButton.text = status.IsOptimized ? "Already optimized" : $"Apply {status.Diffs.Count} change(s)";
            applyButton.SetEnabled(!status.IsOptimized);
            revertButton.SetEnabled(status.CanRevert);
        }

        void OnApplyOptimize()
        {
            var count = engine.Diff().Count;
            if (EditorUtility.DisplayDialog("Max WebGL optimize", $"Change {count} Player/Quality/Graphics setting(s)? The previous values are saved and Revert restores them.", "Apply", "Cancel"))
            {
                engine.Apply();
                RefreshOptimize(true);
            }
        }

        void OnRevertOptimize()
        {
            engine.Revert();
            RefreshOptimize(true);
        }
    }
}
