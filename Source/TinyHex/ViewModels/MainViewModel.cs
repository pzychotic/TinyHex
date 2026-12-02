using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.IO;
using System.IO.MemoryMappedFiles;
using TinyHex.Models;
using TinyHex.Services;

namespace TinyHex.ViewModels;

public partial class MainViewModel : ObservableObject, IDisposable
{
    private readonly IDialogService _dialogService;
    private MemoryMappedFile? _mmf;
    private long _fileSize;

    /// <param name="dialogService">Shows the open file dialog and errors.</param>
    /// <param name="searchService">Searches the file for the find bar; searches through a file stream by default.</param>
    public MainViewModel(IDialogService dialogService, IFileSearchService? searchService = null)
    {
        _dialogService = dialogService;
        Search = new SearchViewModel(searchService ?? new FileSearchService(), SelectedOffset, GoToOffset);
    }

    /// <summary>The find bar.</summary>
    public SearchViewModel Search { get; }

    [ObservableProperty]
    private MemoryMappedDataCollection? _records;

    public string WindowTitle => Filename.Length > 0 ? $"TinyHex - {Filename}" : "TinyHex";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WindowTitle))]
    private string _filename = string.Empty;

    public IReadOnlyList<int> BytesPerLineOptions { get; } = [8, 16, 32, 64];

    [ObservableProperty]
    private int _bytesPerLine = 32;

    /// <summary>
    /// Restores the bytes per line (e.g. from saved user settings); values not offered in
    /// <see cref="BytesPerLineOptions"/> are ignored.
    /// </summary>
    public void RestoreBytesPerLine(int? value)
    {
        if (value is int bytesPerLine && BytesPerLineOptions.Contains(bytesPerLine))
            BytesPerLine = bytesPerLine;
    }

    [ObservableProperty]
    private string _goToText = string.Empty;

    [ObservableProperty]
    private int _selectedIndex = -1;

    /// <summary>
    /// Notifier that the view subscribes to in order to scroll the record list.
    /// </summary>
    public ScrollRequestNotifier ScrollRequest { get; } = new();

    partial void OnBytesPerLineChanged(int oldValue, int newValue)
    {
        // keep the selection on the same file offset in the new layout
        long selectedOffset = SelectedIndex >= 0 ? (long)SelectedIndex * oldValue : -1;
        LoadRecords();
        // the current search hit, if any, is what the selection is on
        if (Search.CurrentHitOffset is long hitOffset)
            selectedOffset = hitOffset;
        if (selectedOffset >= 0 && Records != null && selectedOffset / newValue < Records.Count)
            SelectAndScrollTo((int)(selectedOffset / newValue));
    }

    [RelayCommand]
    private void OpenFile()
    {
        var filePath = _dialogService.ShowOpenFileDialog("Open Binary File", "All Files|*.*");
        if (filePath != null)
            LoadFile(filePath);
    }

    [RelayCommand]
    private void Exit() => _dialogService.RequestShutdown();

    [RelayCommand]
    private void Drop(string[]? files)
    {
        // only support one file right now
        if (files?.Length > 0)
            LoadFile(files[0]);
    }

    /// <summary>
    /// Opens <paramref name="filePath"/> for display, e.g. one passed on the command line.
    /// Errors are reported through the dialog service and keep the current file.
    /// </summary>
    public void LoadFile(string filePath)
    {
        MemoryMappedFile mmf;
        long fileSize;
        try
        {
            (mmf, fileSize) = OpenReadOnly(filePath);
        }
        catch (Exception ex)
        {
            _dialogService.ShowError("Error", $"Could not open file:\n{ex.Message}");
            return;
        }

        // only replace the current file once the new one is open, so a failed open keeps it visible
        Records?.Dispose();
        _mmf?.Dispose();
        _mmf = mmf;
        _fileSize = fileSize;
        LoadRecords();
        // the list keeps its scroll position when the records are replaced, so start a new file at the top
        ScrollRequest.Request(0);
        Filename = Path.GetFileName(filePath);
        // search the new file with the open find bar's query
        Search.SetFile(filePath, fileSize);
    }

    /// <summary>
    /// Maps the file read-only, so read-only files and files other processes have open for writing can be viewed.
    /// </summary>
    private static (MemoryMappedFile Mmf, long FileSize) OpenReadOnly(string filePath)
    {
        var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        try
        {
            // an empty file cannot be memory mapped
            if (stream.Length == 0)
                throw new IOException("The file is empty.");

            var mmf = MemoryMappedFile.CreateFromFile(
                stream, null, 0, MemoryMappedFileAccess.Read, HandleInheritability.None, leaveOpen: false);
            return (mmf, stream.Length);
        }
        catch
        {
            stream.Dispose();
            throw;
        }
    }

    [RelayCommand]
    private void GoTo()
    {
        if (!FileOffsetParser.TryParse(GoToText, out long offset) || offset < 0 || offset >= _fileSize)
            return;

        SelectAndScrollTo((int)(offset / BytesPerLine));
    }

    /// <summary>The file offset of the selected row, or 0 without a selection.</summary>
    private long SelectedOffset() => SelectedIndex >= 0 ? (long)SelectedIndex * BytesPerLine : 0;

    private void GoToOffset(long offset) => SelectAndScrollTo((int)(offset / BytesPerLine));

    private void SelectAndScrollTo(int index)
    {
        SelectedIndex = index;
        ScrollRequest.Request(index);
    }

    private void LoadRecords()
    {
        if (_mmf == null)
            return;

        // Clear the selection before swapping the collection: otherwise the ListView searches the whole
        // new collection for the old selected row, reading and formatting every line of the file.
        SelectedIndex = -1;
        Records?.Dispose();
        Records = new MemoryMappedDataCollection(_mmf, _fileSize, BytesPerLine);
    }

    public void Dispose()
    {
        Search.Dispose();
        Records?.Dispose();
        _mmf?.Dispose();
        GC.SuppressFinalize(this);
    }
}
