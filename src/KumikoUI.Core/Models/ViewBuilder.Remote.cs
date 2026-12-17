using KumikoUI.Core.Data;

namespace KumikoUI.Core.Models;

// Server grouping (#359): the group headers come from a remote source's result, with the counts and summaries it
// computed, and an expanded group shows the rows (or child groups) loaded for it so far. Nothing is filtered, sorted or
// grouped here: the server did that.
internal sealed partial class ViewBuilder
{
    /// <summary>Emit the server's groups and the loaded rows of the expanded ones.</summary>
    private void BuildRemoteGroups(List<RemoteGroupNode> roots)
    {
        var view = _view;
        var flat = view.FlatViewBuffer;
        flat.Clear();
        view.FlatView = flat;
        view.GroupLevels = _s.Groups.Length;
        // The pinned rows go around the groups (#356); the loaded rows in group order are for the grid-wide search (#317)
        SplicePinnedRows(() => EmitRemoteLevel(roots, 0, null, -1), () => view.ViewIndices.ToArray());
    }

    private void EmitRemoteLevel(List<RemoteGroupNode> nodes, int level, GroupHeaderInfo? parent, int parentHeader)
    {
        if (level >= _s.Groups.Length) return;
        var view = _view;
        var flat = view.FlatViewBuffer;
        var spec = _s.Groups[level];
        bool innermost = level == _s.Groups.Length - 1;
        var texts = new Dictionary<string, int>(StringComparer.Ordinal);

        for (int n = 0; n < nodes.Count; n++)
        {
            Check(n);
            var node = nodes[n];
            string displayText = DisplayText(spec, node.Key);
            int ordinal = 0;
            if (texts.TryGetValue(displayText, out int seen))
                texts[displayText] = ordinal = seen + 1;
            else
                texts[displayText] = 1;

            bool isExpanded = _s.ExpandedState.TryGetValue(node.KeyPath, out bool state) ? state : _s.DefaultExpanded;
            var info = new GroupHeaderInfo
            {
                Level = level,
                Key = node.Key,
                DisplayText = displayText,
                PropertyName = spec.PropertyName,
                HeaderText = spec.HeaderText,
                ItemCount = node.ItemCount,
                IsExpanded = isExpanded,
                KeyPath = node.KeyPath,
                Parent = parent,
                PathOrdinal = ordinal,
            };

            int header = view.Groups.Count;
            view.Groups.Add(info);
            view.GroupHeaderRows.Add(flat.Count);
            view.GroupHeaderLevels.Add(level);
            view.GroupHeaderParents.Add(parentHeader);
            view.GroupHeaderEnds.Add(flat.Count);
            flat.Add(FlatViewRow.Header(info));

            if (_s.RemoteGroupSummaries) ApplyRemoteGroupSummaries(info, node, isExpanded, innermost);

            if (isExpanded)
            {
                if (node.Children != null)
                {
                    EmitRemoteLevel(node.Children, level + 1, info, header);
                }
                else if (innermost && node.Items != null)
                {
                    for (int i = 0; i < node.LoadedCount; i++)
                    {
                        int sourceIndex = node.ItemStart + i;
                        if (_remotePins?.Contains(sourceIndex) == true) continue;
                        flat.Add(FlatViewRow.Data(sourceIndex));
                        view.ViewIndices.Add(sourceIndex);
                    }
                }

                if (info.Summaries is { } rows)
                {
                    for (int si = 0; si < rows.Count; si++)
                        flat.Add(FlatViewRow.Summary(info, si));
                }
            }

            view.GroupHeaderEnds[header] = flat.Count;
        }
    }

    /// <summary>The caption and (expanded groups) group summary rows of a server group, from the server's values.</summary>
    private void ApplyRemoteGroupSummaries(GroupHeaderInfo info, RemoteGroupNode node, bool isExpanded, bool isInnermost)
    {
        var values = node.Summaries;
        if (_s.Caption is { Columns.Count: > 0 } caption)
        {
            info.CaptionText = SummaryText.BuildCaptionFromValues(caption.Columns, caption.FormatTemplate,
                d => KumikoRemoteResult.Lookup(values, d), _s.Comparer.Culture, _s.Strings);
        }
        if (!isExpanded || _s.GroupSummaries.Length == 0) return;

        var specs = new List<SummaryRowSpec>(_s.GroupSummaries.Length);
        var rows = new List<ComputedSummaryRow>(_s.GroupSummaries.Length);
        foreach (var row in _s.GroupSummaries)
        {
            if (row.Levels == GroupSummaryLevels.Innermost && !isInnermost) continue;
            specs.Add(row);
            rows.Add(SummaryText.BuildRowFromValues(row.Name, row.Title, row.Columns,
                d => KumikoRemoteResult.Lookup(values, d), _s.Comparer.Culture, _s.Strings));
        }
        if (rows.Count == 0) return;
        info.Summaries = rows;
        info.SummaryRowSpecs = specs.ToArray();
    }
}
