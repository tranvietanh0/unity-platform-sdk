using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace VanhTran.PlatformSdk.Editor
{
    internal sealed partial class PlatformBuildWindow
    {
        TextField outDirField;
        Button buildButton;
        Label buildStatus;
        Label resultStamp;
        VisualElement problemList;
        VisualElement resultTable;
        VisualElement resultActions;
        List<PortalResult> shownResults = new List<PortalResult>();

        VisualElement CreateBuildCard()
        {
            var card = WindowStyle.Card("Build & Package", out _);
            var line = WindowStyle.Row();
            outDirField = new TextField("Output folder") { value = BuildService.OutDir };
            outDirField.style.flexGrow = 1;
            outDirField.RegisterValueChangedCallback(e => BuildService.OutDir = e.newValue);
            buildButton = WindowStyle.Primary("Build & Package", OnBuild);
            buildButton.style.marginLeft = 6;
            line.Add(outDirField);
            line.Add(buildButton);
            card.Add(line);
            problemList = new VisualElement();
            card.Add(problemList);
            buildStatus = WindowStyle.Note(string.Empty, WindowStyle.Dim);
            card.Add(buildStatus);
            resultStamp = WindowStyle.Note(string.Empty, WindowStyle.Dim);
            card.Add(resultStamp);
            resultTable = new VisualElement();
            resultTable.style.marginTop = 6;
            card.Add(resultTable);
            resultActions = WindowStyle.Row();
            resultActions.style.marginTop = 6;
            card.Add(resultActions);
            return card;
        }

        void RefreshBuildCard()
        {
            if (buildButton == null)
            {
                return;
            }

            problemList.Clear();
            var problems = PortalChecklist.BlockingProblems(settings);
            problems.ForEach(p => problemList.Add(WindowStyle.Note(p, WindowStyle.Bad)));
            buildButton.SetEnabled(problems.Count == 0 && !busy);
            if (shownResults.Count == 0)
            {
                ShowResults(BuildService.LastResults(outDirField.value));
            }
        }

        void OnBuild()
        {
            busy = true;
            buildButton.SetEnabled(false);
            var outcome = BuildService.Run(outDirField.value);
            busy = false;
            buildStatus.text = outcome.Summary;
            buildStatus.style.color = outcome.Code == PlatformExitCode.Ok ? WindowStyle.Good : WindowStyle.Bad;
            ShowResults(outcome.Results);
            RefreshOptimize(true);
            RefreshBuildCard();
        }

        void ShowResults(List<PortalResult> results)
        {
            shownResults = results;
            var stamp = BuildService.LastResultsStamp(outDirField.value);
            resultStamp.text = stamp.Length == 0 ? string.Empty : "Size report written " + stamp;
            resultTable.Clear();
            resultActions.Clear();
            if (results.Count == 0)
            {
                return;
            }

            resultTable.Add(ResultLine(new[] { "Portal", "Compression", "Initial MB", "Zip MB", "Budget MB", "Gate" }, null, null));
            foreach (var r in results)
            {
                resultTable.Add(ResultLine(new[] { r.portal, r.compression, BuildResults.Mb(r.initialBytes), BuildResults.Mb(r.zipBytes),
                    r.budgetBytes > 0 ? BuildResults.Mb(r.budgetBytes) : "none", r.passed ? "PASS" : "FAIL" }, r.passed ? WindowStyle.Good : WindowStyle.Bad, r));
                if (!r.passed)
                {
                    resultTable.Add(WindowStyle.Note(r.message, WindowStyle.Bad));
                }
            }

            resultActions.Add(WindowStyle.Secondary("Open dist folder", () => BuildService.RevealFolder(outDirField.value)));
        }

        VisualElement ResultLine(string[] cells, Color? gateColor, PortalResult result)
        {
            var row = WindowStyle.Row();
            var widths = new[] { 110f, 90f, 80f, 70f, 80f, 50f };
            for (var i = 0; i < cells.Length; i++)
            {
                var cell = new Label(cells[i]);
                cell.style.width = widths[i];
                if (!gateColor.HasValue)
                {
                    cell.style.unityFontStyleAndWeight = FontStyle.Bold;
                    cell.style.color = WindowStyle.Dim;
                }
                else if (i == cells.Length - 1)
                {
                    cell.style.color = gateColor.Value;
                }

                row.Add(cell);
            }

            if (result != null && !string.IsNullOrEmpty(result.zip))
            {
                var zip = BuildService.FullZipPath(outDirField.value, result);
                row.Add(Spaced(WindowStyle.Secondary("Open zip", () => BuildService.OpenFile(zip))));
                row.Add(Spaced(WindowStyle.Secondary("Copy path", () => GUIUtility.systemCopyBuffer = zip)));
            }

            return row;
        }

        static Button Spaced(Button button)
        {
            button.style.marginLeft = 6;
            return button;
        }
    }
}
