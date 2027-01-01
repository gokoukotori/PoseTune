using System;
using System.Collections.Generic;
using System.Linq;
using Gokoukotori.PoseTune;
using UnityEditor;
using UnityEngine;

namespace Gokoukotori.PoseTune.Editor
{
    internal sealed class ParameterPlanPreviewRow
    {
        public ParameterPlanPreviewRow(ParameterDefinition parameter)
        {
            Name = parameter.Name ?? "";
            ValueType = parameter.ValueType;
            SyncType = parameter.SyncType;
            LocalOnly = parameter.LocalOnly;
            Saved = parameter.Saved;
            SyncedCost = parameter.SyncedCost;

            var typeLabel = ValueType == PoseTuneParameterValueType.Float && parameter.IsUnsigned
                ? "Unsigned Float"
                : ValueType.ToString();
            var syncLabel = SyncedCost > 0 ? "同期" : "同期なし";
            AttributesLabel = $"{typeLabel} / {syncLabel} {SyncedCost} bit" +
                              (LocalOnly ? " / ローカル" : "") +
                              (Saved ? " / 保存" : "");
        }

        public string Name { get; }
        public PoseTuneParameterValueType ValueType { get; }
        public PoseTuneParameterSyncType SyncType { get; }
        public bool LocalOnly { get; }
        public bool Saved { get; }

        public int SyncedCost { get; }
        public string AttributesLabel { get; }
    }

    internal sealed class ParameterPlanPreviewModel
    {
        private ParameterPlanPreviewModel(IReadOnlyList<ParameterPlanPreviewRow> rows)
        {
            Rows = rows;
            SyncedCount = rows.Count(row => row.SyncedCost > 0);
            SyncedCost = rows.Sum(row => row.SyncedCost);
            SavedBits = rows.Where(row => row.SyncedCost > 0 && row.ValueType != PoseTuneParameterValueType.Bool)
                .Sum(row => 8 - row.SyncedCost);
        }

        public IReadOnlyList<ParameterPlanPreviewRow> Rows { get; }
        public int TotalCount => Rows.Count;
        public int SyncedCount { get; }
        public int SyncedCost { get; }
        public int SavedBits { get; }

        public static ParameterPlanPreviewModel Create(ParameterPlan plan)
        {
            var parameters = plan != null
                ? plan.Parameters.AsEnumerable()
                : Enumerable.Empty<ParameterDefinition>();
            var rows = parameters
                .Where(parameter => parameter != null && !parameter.AnimatorOnly)
                .GroupBy(parameter => parameter.Name ?? "", StringComparer.Ordinal)
                .Select(group => new ParameterPlanPreviewRow(group.First()))
                .OrderBy(row => row.Name, StringComparer.Ordinal)
                .ToList();
            return new ParameterPlanPreviewModel(rows);
        }
    }

    internal sealed class ParameterPlanPreviewSnapshot
    {
        public ParameterPlanPreviewSnapshot(
            ParameterPlanPreviewModel model,
            IReadOnlyList<string> errors)
        {
            Model = model;
            Errors = errors ?? Array.Empty<string>();
        }

        public ParameterPlanPreviewModel Model { get; }
        public IReadOnlyList<string> Errors { get; }
    }

    internal sealed class ParameterPlanPreviewRenderer : IDisposable
    {
        private readonly PoseTuneRootSnapshotCache<ParameterPlanPreviewSnapshot> _cache;

        public ParameterPlanPreviewRenderer()
            : this(CreateSnapshot)
        {
        }

        internal ParameterPlanPreviewRenderer(Func<PoseTuneRoot, ParameterPlanPreviewSnapshot> createSnapshot)
        {
            _cache = new PoseTuneRootSnapshotCache<ParameterPlanPreviewSnapshot>(createSnapshot);
        }

        public void Invalidate()
        {
            _cache.Invalidate();
        }

        public void Dispose()
        {
            _cache.Dispose();
        }

        public void Draw(PoseTuneRoot root)
        {
            if (root == null)
            {
                return;
            }

            var snapshot = GetSnapshot(root);
            foreach (var error in snapshot.Errors)
            {
                EditorGUILayout.HelpBox(error, MessageType.Error);
            }

            if (snapshot.Model != null)
            {
                Draw(snapshot.Model);
            }
        }

        internal ParameterPlanPreviewSnapshot GetSnapshot(PoseTuneRoot root)
        {
            return _cache.Get(root);
        }

        private static ParameterPlanPreviewSnapshot CreateSnapshot(PoseTuneRoot root)
        {
            var graph = new PoseGraphCollector().Collect(root);
            var report = new PoseValidator().Validate(graph);
            if (report.HasErrors)
            {
                return new ParameterPlanPreviewSnapshot(
                    null,
                    report.Errors.Select(issue => $"{issue.Code}: {issue.Message}").ToList());
            }

            try
            {
                var parameters = new ParameterAllocator().AllocateStrict(graph);
                return new ParameterPlanPreviewSnapshot(
                    ParameterPlanPreviewModel.Create(parameters),
                    Array.Empty<string>());
            }
            catch (Exception ex)
            {
                return new ParameterPlanPreviewSnapshot(null, new[] { ex.Message });
            }
        }

        private static void Draw(ParameterPlanPreviewModel model)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                GUILayout.Label($"Expression Parameters  {model.TotalCount} 個（同期 {model.SyncedCount} 個）", EditorStyles.wordWrappedLabel);
                GUILayout.Label($"PoseTune の同期容量  {model.SyncedCost} bit（従来比 {model.SavedBits} bit 削減）", EditorStyles.wordWrappedLabel);
            }

            if (model.TotalCount == 0)
            {
                EditorGUILayout.HelpBox("使用予定パラメータはありません。", MessageType.Info);
                return;
            }

            foreach (var row in model.Rows)
            {
                DrawRow(row);
            }
        }

        private static void DrawRow(ParameterPlanPreviewRow row)
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
            {
                if (EditorGUIUtility.currentViewWidth < 500f)
                {
                    GUILayout.Label($"{row.Name}\n{row.AttributesLabel}", EditorStyles.wordWrappedLabel);
                    return;
                }

                GUILayout.Label(row.Name, EditorStyles.wordWrappedLabel, GUILayout.ExpandWidth(true));
                GUILayout.Label(row.AttributesLabel, EditorStyles.wordWrappedLabel, GUILayout.Width(270));
            }
        }
    }
}
