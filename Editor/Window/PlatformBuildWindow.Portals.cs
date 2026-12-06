using System;
using UnityEngine.UIElements;

namespace VanhTran.PlatformSdk.Editor
{
    internal sealed partial class PlatformBuildWindow
    {
        VisualElement portalList;
        VisualElement portalBadgeHost;

        VisualElement CreatePortalCard()
        {
            var card = WindowStyle.Card("Portals", out portalBadgeHost);
            portalList = new VisualElement();
            card.Add(portalList);
            return card;
        }

        void RefreshPortals()
        {
            portalList.Clear();
            foreach (var row in PortalChecklist.Rows(settings))
            {
                portalList.Add(CreatePortalRow(row));
            }

            RefreshPortalBadge();
        }

        void RefreshPortalBadge()
        {
            portalBadgeHost.Clear();
            var problems = PortalChecklist.BlockingProblems(settings);
            portalBadgeHost.Add(problems.Count == 0 ? WindowStyle.Badge("Ready", WindowStyle.Good) : WindowStyle.Badge("Needs attention", WindowStyle.Warn));
            RefreshBuildCard();
        }

        VisualElement CreatePortalRow(PortalRow row)
        {
            var box = new VisualElement();
            box.style.marginBottom = 6;
            var line = WindowStyle.Row();
            var warning = WindowStyle.Note(string.Empty, WindowStyle.Warn);
            var toggle = new Toggle(row.Name) { value = row.Enabled };
            toggle.style.minWidth = 190;
            toggle.RegisterValueChangedCallback(e => Edit(() => PortalChecklist.SetEnabled(settings, row.Id, e.newValue), row.Id, warning));
            line.Add(toggle);
            var compression = new EnumField(row.CompressionOverride);
            compression.style.width = 90;
            compression.tooltip = $"Compression for this portal's build. Auto uses the portal default ({row.Compression}).";
            compression.RegisterValueChangedCallback(e => Edit(() => PortalChecklist.SetCompression(settings, row.Id, (CompressionRequirement)e.newValue), row.Id, warning));
            line.Add(compression);
            line.Add(WindowStyle.Note(row.Compression, WindowStyle.Dim));
            if (row.NeedsGameId || !string.IsNullOrEmpty(row.GameId))
            {
                var gameId = new TextField { value = row.GameId, tooltip = "gameId from the portal dashboard" };
                gameId.style.flexGrow = 1;
                gameId.style.marginLeft = 6;
                gameId.RegisterValueChangedCallback(e => Edit(() => PortalChecklist.SetGameId(settings, row.Id, e.newValue), row.Id, warning));
                line.Add(gameId);
            }

            box.Add(line);
            box.Add(warning);
            ShowWarning(row.Id, warning);
            return box;
        }

        void Edit(Action change, string id, Label warning)
        {
            change();
            ShowWarning(id, warning);
            RefreshPortalBadge();
        }

        void ShowWarning(string id, Label warning)
        {
            var text = PortalChecklist.Row(settings, id).Warning;
            warning.text = text ?? string.Empty;
            warning.style.display = text == null ? DisplayStyle.None : DisplayStyle.Flex;
        }
    }
}
