using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ScreenForge.Core.Enums;
using ScreenForge.Core.Interfaces;
using ScreenForge.Core.Models;

namespace ScreenForge.App.ViewModels;

public sealed partial class LibraryViewModel : ObservableObject
{
    private readonly IRecordingStorage _storage;
    private readonly IRecordingService _recordingService;
    private List<RecordingMetadata> _allRecordings = [];

    [ObservableProperty]
    private string _searchQuery = string.Empty;

    [ObservableProperty]
    private string _selectedSort = "Newest First";

    [ObservableProperty]
    private string _statusMessage = string.Empty;

    public IReadOnlyList<string> SortOptions { get; } =
    [
        "Newest First",
        "Oldest First",
        "Name (A–Z)",
        "Largest First"
    ];

    public ObservableCollection<RecordingMetadata> Recordings { get; } = new();
    public bool HasRecordings => Recordings.Count > 0;
    public bool IsEmpty => Recordings.Count == 0;

    public LibraryViewModel(IRecordingStorage storage, IRecordingService recordingService)
    {
        _storage = storage;
        _recordingService = recordingService;
        _recordingService.StateChanged += (_, state) =>
        {
            if (state == RecordingState.Completed)
            {
                Application.Current?.Dispatcher.InvokeAsync(() => RefreshCommand.Execute(null));
            }
        };
        _ = RefreshAsync();
    }

    partial void OnSearchQueryChanged(string value) => ApplyFilterAndSort();
    partial void OnSelectedSortChanged(string value) => ApplyFilterAndSort();

    [RelayCommand]
    public async Task RefreshAsync(CancellationToken cancellationToken = default)
    {
        StatusMessage = string.Empty;
        try
        {
            string dir = _storage.GetDefaultOutputDirectory();
            _allRecordings = (await _storage.GetRecordingsAsync(dir, cancellationToken)).ToList();
            ApplyFilterAndSort();
        }
        catch (Exception ex)
        {
            StatusMessage = $"Failed to load recordings: {ex.Message}";
        }
    }

    [RelayCommand]
    private void Play(RecordingMetadata? item)
    {
        if (item is null) return;
        try
        {
            Process.Start(new ProcessStartInfo(item.FilePath) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            StatusMessage = $"Unable to open file: {ex.Message}";
        }
    }

    [RelayCommand]
    private void OpenFolder()
    {
        try
        {
            string dir = _storage.GetDefaultOutputDirectory();
            Process.Start(new ProcessStartInfo("explorer.exe", dir) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            StatusMessage = $"Unable to open folder: {ex.Message}";
        }
    }

    [RelayCommand]
    private async Task DeleteAsync(RecordingMetadata? item)
    {
        if (item is null) return;

        var confirm = MessageBox.Show(
            $"Delete '{item.FileName}' permanently?",
            "Confirm Delete",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (confirm != MessageBoxResult.Yes) return;

        try
        {
            await _storage.DeleteRecordingAsync(item.FilePath);
            await RefreshAsync();
        }
        catch (Exception ex)
        {
            StatusMessage = $"Delete failed: {ex.Message}";
        }
    }

    private void ApplyFilterAndSort()
    {
        IEnumerable<RecordingMetadata> query = _allRecordings;

        if (!string.IsNullOrWhiteSpace(SearchQuery))
        {
            query = query.Where(r => r.FileName.Contains(SearchQuery, StringComparison.OrdinalIgnoreCase));
        }

        query = SelectedSort switch
        {
            "Oldest First" => query.OrderBy(r => r.CreatedAt),
            "Name (A–Z)" => query.OrderBy(r => r.FileName, StringComparer.OrdinalIgnoreCase),
            "Largest First" => query.OrderByDescending(r => r.FileSizeBytes),
            _ => query.OrderByDescending(r => r.CreatedAt)
        };

        Recordings.Clear();
        foreach (var item in query) Recordings.Add(item);

        OnPropertyChanged(nameof(HasRecordings));
        OnPropertyChanged(nameof(IsEmpty));
    }
}
