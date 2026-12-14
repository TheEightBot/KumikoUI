using System;
using System.Collections.Generic;
using KumikoUI.Core.Input;
using KumikoUI.Core.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using SampleApp.Shared;

namespace SampleApp.Uno;

/// <summary>
/// Events and selection (← SampleApp.Maui EventsPage): <c>CellTapped</c>, <c>HeaderTapped</c>,
/// <c>ContextMenuRequested</c>, <c>RowDoubleTapped</c>, <c>ValidationFailed</c> and <c>SelectionChanged</c> written
/// to a log, the selection modes, a <c>CellValidator</c>, and saving and restoring the layout with
/// <c>KumikoLayoutState</c>.
/// </summary>
public sealed partial class EventsPage : Page
{
    private const string LayoutKey = "EventsPage.GridLayout";
    private const int MaxLogLines = 40;

    private static readonly KumikoSelectionMode[] Modes =
        { KumikoSelectionMode.Extended, KumikoSelectionMode.Single, KumikoSelectionMode.Multiple, KumikoSelectionMode.None };

    private readonly List<string> _log = new();
    private int _modeIndex;
    private bool _heavyScroll;

    public EventsPage()
    {
        this.InitializeComponent();
        languagePicker.ItemsSource = ShowcaseData.Languages.Select(l => l.Name).ToList();
        languagePicker.SelectedIndex = 0;
        kumiko.ItemsSource = ShowcaseData.CreateRows(200, n => $"Assets/Avatars/avatar-{n}.png");
        kumiko.CellValidator = ShowcaseData.Validate;
        kumiko.TableSummaryRows.Add(new TableSummaryRow("Totals")
        {
            Title = "Total",
            Columns = { new SummaryColumnDescription("Salary", SummaryType.Sum, "C0") },
        });

        kumiko.CellTapped += (_, e) => Log(ShowcaseData.Describe(e));
        kumiko.HeaderTapped += (_, e) => Log(ShowcaseData.Describe(e));
        kumiko.CellPointerEntered += (_, e) => Log($"CellPointerEntered: {e.Region} row {e.RowIndex}, column {e.ColumnIndex}");
        kumiko.CellPointerExited += (_, e) => Log($"CellPointerExited: {e.Region} row {e.RowIndex}, column {e.ColumnIndex}");
        kumiko.ContextMenuRequested += (_, e) => Log(ShowcaseData.Describe(e));
        kumiko.RowDoubleTapped += (_, e) => Log($"RowDoubleTapped: row {e.RowIndex}");
        kumiko.ValidationFailed += (_, e) => Log(ShowcaseData.Describe(e));
        kumiko.CellValueChanged += (_, e) => Log($"CellValueChanged: {e.Column.Header} = {e.NewValue}");

        // The Delete key (Command+Backspace on a Mac keyboard) removes the selected rows from ItemsSource; RowsDeleting
        // could cancel it, RowsDeleted reports what happened
        kumiko.AllowDeleting = true;
        kumiko.RowsDeleting += (_, e) => Log($"RowsDeleting: {e.Items.Count} row(s), trigger {e.Trigger}");
        kumiko.RowsDeleted += (_, e) => Log($"RowsDeleted: {e.Items.Count} row(s), {e.Result}");
        // Key bindings (#342): PreviewKeyDown sees every key first (set Handled to take it); Ctrl+D is not a grid key by
        // default, so bind it to a command
        kumiko.KeyBindings[new KumikoShortcut(KumikoKey.D, InputModifiers.Control)] = KumikoKeyCommand.SelectAll;
        kumiko.PreviewKeyDown += (_, e) =>
        {
            if (e.Command != KumikoKeyCommand.None) Log($"PreviewKeyDown: {e.Key} runs {e.Command}");
        };
        kumiko.SelectionChanged += (_, e) =>
        {
            Log(ShowcaseData.Describe(e));
            selectionLabel.Text = $"Selected: {(kumiko.SelectedItem as ShowcaseRow)?.Name ?? "none"} ({kumiko.SelectedItems?.Count ?? 0} selected)";
        };
    }

    private void Log(string line)
    {
        _log.Insert(0, line);
        if (_log.Count > MaxLogLines) _log.RemoveAt(_log.Count - 1);
        logBox.Text = string.Join(Environment.NewLine, _log);
    }

    private void OnToggleModeClicked(object sender, RoutedEventArgs e)
    {
        _modeIndex = (_modeIndex + 1) % Modes.Length;
        kumiko.GridSelectionMode = Modes[_modeIndex];
        modeToggle.Content = $"Selection: {Modes[_modeIndex]}";
    }

    private void OnSaveLayoutClicked(object sender, RoutedEventArgs e)
    {
        Windows.Storage.ApplicationData.Current.LocalSettings.Values[LayoutKey] = kumiko.GetLayoutState(ShowcaseData.LayoutOptions).ToJson();
        Log("Layout saved: columns, grouping, expanded groups, selection, scroll position and summaries");
    }

    private void OnRestoreLayoutClicked(object sender, RoutedEventArgs e)
    {
        if (Windows.Storage.ApplicationData.Current.LocalSettings.Values[LayoutKey] is not string json)
        {
            Log("Nothing saved yet");
            return;
        }

        kumiko.ApplyLayoutState(KumikoLayoutState.FromJson(json), ShowcaseData.LayoutOptions);
        groupToggle.Content = kumiko.GroupDescriptions.Count > 0 ? "Group: Department" : "Group: Off";
        Log("Layout restored");
    }

    private void OnToggleGroupClicked(object sender, RoutedEventArgs e)
    {
        if (kumiko.GroupDescriptions.Count == 0)
            kumiko.GroupDescriptions.Add(new GroupDescription("Department"));
        else
            kumiko.GroupDescriptions.Clear();
        groupToggle.Content = kumiko.GroupDescriptions.Count > 0 ? "Group: Department" : "Group: Off";
    }

    private void OnLanguageChanged(object sender, SelectionChangedEventArgs e)
    {
        if (languagePicker.SelectedIndex >= 0) ShowcaseData.SetLanguage(kumiko.DataSource, languagePicker.SelectedIndex);
    }

    private void OnToggleScrollClicked(object sender, RoutedEventArgs e)
    {
        _heavyScroll = !_heavyScroll;
        kumiko.ScrollSettings = _heavyScroll ? ShowcaseData.HeavyScrolling : new ScrollSettings();
        scrollToggle.Content = _heavyScroll ? "Scrolling: Heavy" : "Scrolling: Default";
    }

    private void OnClearLogClicked(object sender, RoutedEventArgs e)
    {
        _log.Clear();
        logBox.Text = string.Empty;
    }
}
