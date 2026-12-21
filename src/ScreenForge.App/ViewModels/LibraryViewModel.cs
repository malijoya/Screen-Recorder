using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ScreenForge.App.ViewModels;

public sealed partial class LibraryViewModel : ObservableObject
{
    [ObservableProperty]
    private string _searchQuery = string.Empty;

    [ObservableProperty]
    private string _selectedSort = "Newest First";

    public IReadOnlyList<string> SortOptions { get; } =
    [
        "Newest First",
        "Oldest First",
        "Name (A–Z)",
        "Largest First"
    ];

    public ObservableCollection<RecordingItemSample> Recordings { get; } = new();

    public bool HasRecordings => Recordings.Count > 0;
}
