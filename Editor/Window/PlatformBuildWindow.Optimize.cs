using UnityEditor;
using UnityEngine.UIElements;

namespace VanhTran.PlatformSdk.Editor
{
    internal sealed partial class PlatformBuildWindow
    {
        VisualElement optimizeBadgeHost;
        VisualElement diffList;
        VisualElement aggressiveList;
        VisualElement problemHost;
        Button applyButton;
        Button revertButton;
        string shownSignature;

        VisualElement CreateOptimizeCard()
        {
            var card = WindowStyle.Card("Max WebGL optimize", out optimizeBadgeHost);
            card.Add(WindowStyle.Note("Apply changes every pending Safe setting plus the risky rows you tick below. The list shows what will change; Revert restores the previous values.", WindowStyle.Dim));
            diffList = new VisualElement();
            card.Add(diffList);
            var risky = new Label("Risky settings (opt-in, saved with the project)");
            risky.style.unityFontStyleAndWeight = UnityEngine.FontStyle.Bold;
            risky.style.marginTop = 8;
            card.Add(risky);
            aggressiveList = new VisualElement();
            card.Add(aggressiveList);
            problemHost = new VisualElement();
            card.Add(problemHost);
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
            var status = OptimizeService.Status();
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

            aggressiveList.Clear();
            foreach (var item in status.Aggressive)
            {
                aggressiveList.Add(CreateAggressiveRow(item));
            }

            problemHost.Clear();
            if (status.Problem != null)
            {
                problemHost.Add(WindowStyle.Note($"The revert snapshot is unreadable ({status.Problem}); Revert is off.", WindowStyle.Bad));
            }

            applyButton.text = status.IsOptimized ? "Already optimized" : $"Apply {status.Diffs.Count} change(s)";
            applyButton.SetEnabled(!status.IsOptimized);
            revertButton.SetEnabled(status.CanRevert);
        }

        VisualElement CreateAggressiveRow(AggressiveRow item)
        {
            var box = new VisualElement();
            box.style.marginTop = 4;
            var toggle = new Toggle(item.Label) { value = item.Ticked };
            toggle.RegisterValueChangedCallback(e =>
            {
                OptimizeService.SetTicked(item.Id, e.newValue);
                rootVisualElement.schedule.Execute(() => RefreshOptimize(true));
            });
            box.Add(toggle);
            box.Add(WindowStyle.Note(item.Warning, WindowStyle.Warn));
            box.Add(WindowStyle.Note(item.Met ? $"now: {item.Current} (nothing to change)" : $"now: {item.Current}  →  {item.Target}", WindowStyle.Dim));
            return box;
        }

        void OnApplyOptimize()
        {
            var status = OptimizeService.Status();
            var message = $"Change {status.Diffs.Count} setting(s), {status.RiskyCount} of them risky ones you ticked? The previous values are saved and Revert restores them.";
            if (EditorUtility.DisplayDialog("Max WebGL optimize", message, "Apply", "Cancel"))
            {
                OptimizeService.Apply();
                RefreshOptimize(true);
            }
        }

        void OnRevertOptimize()
        {
            if (EditorUtility.DisplayDialog("Revert optimize", "Restore the settings Apply changed? A setting you changed yourself since is left as it is.", "Revert", "Cancel"))
            {
                EditorUtility.DisplayDialog("Revert optimize", OptimizeService.Revert(), "OK");
                RefreshOptimize(true);
            }
        }
    }
}
