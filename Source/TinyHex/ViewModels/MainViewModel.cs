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
    [NotifyPropertyChangedFor(nameof(HasFile))]
    private MemoryMappedDataCollection? _records;

    /// <summary>A file is open.</summary>
    public bool HasFile => Records != null;

    /// <summary>The file offset of the byte cursor, or -1 without a file.</summary>
    [ObservableProperty]
    private long _cursorOffset = -1;

    /// <summary>Multi-byte values are read big-endian rather than little-endian.</summary>
    [ObservableProperty]
    private bool _isBigEndian;

    /// <summary>The bytes at the cursor read as numbers; null without a file.</summary>
    [ObservableProperty]
    private ByteInspection? _inspection;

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

    partial void OnBytesPerLineChanged(int value)
    {
        // keep the cursor on the same file offset in the new layout
        LoadRecords();
        if (CursorOffset >= 0)
            MoveCursorTo(CursorOffset);
    }

    partial void OnSelectedIndexChanged(int value)
    {
        // a row selected in the list (e.g. by a click on its offset) takes the cursor, in the same column
        if (value < 0 || CursorOffset < 0 || CursorOffset / BytesPerLine == value)
            return;
        long offset = Math.Min((long)value * BytesPerLine + CursorOffset % BytesPerLine, _fileSize - 1);
        CursorOffset = offset;
    }

    partial void OnCursorOffsetChanged(long value) => UpdateInspection();

    partial void OnIsBigEndianChanged(bool value) => UpdateInspection();

    /// <summary>Puts the cursor on file offset <paramref name="offset"/> (clamped to the file), selects its row and
    /// scrolls to it.</summary>
    [RelayCommand]
    public void MoveCursorTo(long offset)
    {
        if (Records == null)
            return;

        CursorOffset = Math.Clamp(offset, 0, _fileSize - 1);
        SelectAndScrollTo((int)(CursorOffset / BytesPerLine));
    }

    /// <summary>Moves the cursor by a key: a byte, a row, a page, or to the start or end of the row or file.</summary>
    [RelayCommand]
    private void MoveCursor(CursorMoveRequest request)
    {
        if (Records == null)
            return;

        long cursor = CursorOffset, bytesPerLine = BytesPerLine, last = _fileSize - 1;
        long rowStart = cursor - cursor % bytesPerLine;
        MoveCursorTo(request.Move switch
        {
            CursorMove.Left => cursor - 1,
            CursorMove.Right => cursor + 1,
            CursorMove.Up => RowsUp(1),
            CursorMove.Down => RowsDown(1),
            CursorMove.PageUp => RowsUp(Math.Max(1, request.PageRows)),
            CursorMove.PageDown => RowsDown(Math.Max(1, request.PageRows)),
            CursorMove.RowStart => rowStart,
            CursorMove.RowEnd => rowStart + bytesPerLine - 1,
            CursorMove.FileStart => 0,
            CursorMove.FileEnd => last,
            _ => cursor,
        });

        // past the first or last row: stop in that row, in the same column (or at the end of a short last row)
        long RowsUp(int rows)
        {
            long up = cursor - rows * bytesPerLine;
            return up >= 0 ? up : cursor % bytesPerLine;
        }

        long RowsDown(int rows)
        {
            long down = cursor + rows * bytesPerLine;
            return down <= last
                ? down
                : Math.Max(cursor, Math.Min(last - last % bytesPerLine + cursor % bytesPerLine, last));
        }
    }

    private void UpdateInspection() =>
        Inspection = Records != null && CursorOffset >= 0
            ? ByteInspector.Inspect(Records.ReadBytes(CursorOffset, ByteInspector.MaxLength), CursorOffset, IsBigEndian)
            : null;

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
        CursorOffset = 0;
        MoveCursorTo(0);
        UpdateInspection(); // also when the cursor was at 0 in the previous file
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

        MoveCursorTo(offset);
    }

    /// <summary>The file offset of the cursor, or 0 without a file.</summary>
    private long SelectedOffset() => Math.Max(CursorOffset, 0);

    private void GoToOffset(long offset) => MoveCursorTo(offset);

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
