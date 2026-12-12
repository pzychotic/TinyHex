using TinyHex.Models;
using TinyHex.Tests.TestSupport;
using TinyHex.ViewModels;

namespace TinyHex.Tests.ViewModels;

[TestFixture]
public class MainViewModelTests
{
    private TempFile _file = null!;
    private FakeDialogService _dialogService = null!;
    private MainViewModel _vm = null!;

    [SetUp]
    public void SetUp()
    {
        _file = TempFile.WithSequentialBytes(256);
        _dialogService = new FakeDialogService();
        _vm = new MainViewModel(_dialogService);
    }

    [TearDown]
    public void TearDown()
    {
        _vm.Dispose();
        _file.Dispose();
    }

    private void OpenTestFile()
    {
        _dialogService.OpenFileResult = _file.Path;
        _vm.OpenFileCommand.Execute(null);
    }

    [Test]
    public void Defaults()
    {
        Assert.That(_vm.BytesPerLineOptions, Is.EqualTo(new[] { 8, 16, 32, 64 }));
        Assert.That(_vm.BytesPerLine, Is.EqualTo(32));
        Assert.That(_vm.Records, Is.Null);
        Assert.That(_vm.SelectedIndex, Is.EqualTo(-1));
        Assert.That(_vm.Filename, Is.Empty);
        Assert.That(_vm.WindowTitle, Is.EqualTo("TinyHex"));
    }

    [Test]
    public void ExitCommand_RequestsShutdown()
    {
        _vm.ExitCommand.Execute(null);

        Assert.That(_dialogService.ShutdownRequested, Is.True);
    }

    [Test]
    public void OpenFile_Cancelled_LeavesRecordsEmpty()
    {
        _dialogService.OpenFileResult = null;
        _vm.OpenFileCommand.Execute(null);

        Assert.That(_vm.Records, Is.Null);
        Assert.That(_vm.WindowTitle, Is.EqualTo("TinyHex"));
    }

    [Test]
    public void OpenFile_ShowsFilenameInWindowTitle()
    {
        var changed = new List<string?>();
        _vm.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        OpenTestFile();

        Assert.That(_vm.Filename, Is.EqualTo(Path.GetFileName(_file.Path)));
        Assert.That(_vm.WindowTitle, Is.EqualTo($"TinyHex - {Path.GetFileName(_file.Path)}"));
        Assert.That(changed, Does.Contain(nameof(MainViewModel.WindowTitle)));
    }

    [Test]
    public void OpenFile_LoadsRecords()
    {
        OpenTestFile();

        Assert.That(_vm.Records, Is.Not.Null);
        Assert.That(_vm.Records!.Count, Is.EqualTo(256 / 32));
        Assert.That(_vm.Records[1].ToString(), Does.StartWith("00000020: 20 21"));
    }

    [Test]
    public void Drop_LoadsFirstFile()
    {
        _vm.DropCommand.Execute(new[] { _file.Path, "ignored.bin" });

        Assert.That(_vm.Records, Is.Not.Null);
        Assert.That(_vm.Records!.Count, Is.EqualTo(256 / 32));
    }

    [Test]
    public void Drop_NoFiles_LeavesRecordsEmpty()
    {
        _vm.DropCommand.Execute(Array.Empty<string>());
        _vm.DropCommand.Execute(null);

        Assert.That(_vm.Records, Is.Null);
    }

    [TestCase(8)]
    [TestCase(64)]
    public void RestoreBytesPerLine_ValidOption_IsApplied(int value)
    {
        _vm.RestoreBytesPerLine(value);

        Assert.That(_vm.BytesPerLine, Is.EqualTo(value));
    }

    [TestCase(null)]
    [TestCase(0)]
    [TestCase(12)]
    [TestCase(-16)]
    public void RestoreBytesPerLine_MissingOrInvalid_KeepsDefault(int? value)
    {
        _vm.RestoreBytesPerLine(value);

        Assert.That(_vm.BytesPerLine, Is.EqualTo(32));
    }

    [Test]
    public void Drop_MissingFile_ShowsErrorAndLeavesRecordsEmpty()
    {
        _vm.DropCommand.Execute(new[] { Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")) });

        Assert.That(_vm.Records, Is.Null);
        Assert.That(_dialogService.Errors, Has.Count.EqualTo(1));
    }

    [Test]
    public void LoadFile_LoadsRecords()
    {
        _vm.LoadFile(_file.Path);

        Assert.That(_vm.Records, Is.Not.Null);
        Assert.That(_vm.Filename, Is.EqualTo(Path.GetFileName(_file.Path)));
        Assert.That(_dialogService.Errors, Is.Empty);
    }

    [Test]
    public void LoadFile_MissingFile_ShowsErrorAndLeavesRecordsEmpty()
    {
        _vm.LoadFile(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")));

        Assert.That(_vm.Records, Is.Null);
        Assert.That(_dialogService.Errors, Has.Count.EqualTo(1));
        Assert.That(_dialogService.Errors[0], Does.StartWith("Could not open file:"));
    }

    [Test]
    public void Drop_EmptyFile_ShowsError()
    {
        using var empty = new TempFile([]);

        _vm.DropCommand.Execute(new[] { empty.Path });

        Assert.That(_vm.Records, Is.Null);
        Assert.That(_dialogService.Errors, Has.Count.EqualTo(1));
        Assert.That(_dialogService.Errors[0], Does.Contain("empty"));
    }

    [Test]
    public void Drop_LockedFile_ShowsErrorAndKeepsCurrentFile()
    {
        OpenTestFile();
        var before = _vm.Records;
        using var locked = TempFile.WithSequentialBytes(16);
        using var lockStream = new FileStream(locked.Path, FileMode.Open, FileAccess.Read, FileShare.None);

        _vm.DropCommand.Execute(new[] { locked.Path });

        Assert.That(_dialogService.Errors, Has.Count.EqualTo(1));
        Assert.That(_vm.Records, Is.SameAs(before));
        Assert.That(_vm.Records![1].ToString(), Does.StartWith("00000020: 20 21"));
    }

    [Test]
    public void OpenFile_ReadOnlyFile_LoadsRecords()
    {
        File.SetAttributes(_file.Path, FileAttributes.ReadOnly);
        try
        {
            OpenTestFile();

            Assert.That(_dialogService.Errors, Is.Empty);
            Assert.That(_vm.Records!.Count, Is.EqualTo(256 / 32));
        }
        finally
        {
            // release the mapping before clearing the attribute, so TearDown can delete the file
            _vm.Dispose();
            File.SetAttributes(_file.Path, FileAttributes.Normal);
        }
    }

    [Test]
    public void OpenFile_FileOpenForWritingElsewhere_LoadsRecords()
    {
        using var writer = new FileStream(_file.Path, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite);

        OpenTestFile();

        Assert.That(_dialogService.Errors, Is.Empty);
        Assert.That(_vm.Records!.Count, Is.EqualTo(256 / 32));
    }

    [Test]
    public void ChangingBytesPerLine_ReloadsRecords()
    {
        OpenTestFile();
        var before = _vm.Records;

        _vm.BytesPerLine = 8;

        Assert.That(_vm.Records, Is.Not.SameAs(before));
        Assert.That(_vm.Records!.Count, Is.EqualTo(256 / 8));
    }

    [Test]
    public void ChangingBytesPerLine_ClearsSelectionBeforeReplacingRecords()
    {
        OpenTestFile();
        _vm.SelectedIndex = 7;
        int? selectedWhenReplaced = null;
        _vm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(MainViewModel.Records))
                selectedWhenReplaced = _vm.SelectedIndex;
        };

        _vm.BytesPerLine = 8;

        Assert.That(selectedWhenReplaced, Is.EqualTo(-1));
    }

    [TestCase(32, 8, 7, 28)]
    [TestCase(8, 32, 31, 7)]
    [TestCase(8, 32, 5, 1)]
    public void ChangingBytesPerLine_KeepsSelectionOnSameOffset(int from, int to, int selected, int expectedIndex)
    {
        _vm.BytesPerLine = from;
        OpenTestFile();
        _vm.SelectedIndex = selected;
        int? scrolledTo = null;
        _vm.ScrollRequest.ScrollRequested += index => scrolledTo = index;

        _vm.BytesPerLine = to;

        Assert.That(_vm.SelectedIndex, Is.EqualTo(expectedIndex));
        Assert.That(scrolledTo, Is.EqualTo(expectedIndex));
    }

    [Test]
    public void ChangingBytesPerLine_SelectedOffsetInPartialLastLine_SelectsThatLine()
    {
        _file.Dispose();
        _file = TempFile.WithSequentialBytes(40);
        _vm.BytesPerLine = 8;
        OpenTestFile();
        _vm.SelectedIndex = 4; // offset 32, in the short last line of a 32-byte layout

        _vm.BytesPerLine = 32;

        Assert.That(_vm.Records!.Count, Is.EqualTo(2));
        Assert.That(_vm.SelectedIndex, Is.EqualTo(1));
    }

    [Test]
    public void OpenFile_ScrollsToStart()
    {
        int? scrolledTo = null;
        _vm.ScrollRequest.ScrollRequested += index => scrolledTo = index;

        OpenTestFile();

        Assert.That(scrolledTo, Is.EqualTo(0));
    }

    [Test]
    public void OpenFile_PutsTheCursorAtTheStart()
    {
        OpenTestFile();
        _vm.MoveCursorTo(100);

        OpenTestFile();

        Assert.That(_vm.CursorOffset, Is.EqualTo(0));
        Assert.That(_vm.SelectedIndex, Is.EqualTo(0));
        Assert.That(_vm.Inspection!.Int8, Is.EqualTo("0"));
    }

    [Test]
    public void ChangingBytesPerLine_BeforeOpen_IsUsedWhenOpening()
    {
        _vm.BytesPerLine = 16;
        OpenTestFile();

        Assert.That(_vm.Records!.Count, Is.EqualTo(256 / 16));
    }

    [TestCase("64", 2)]
    [TestCase("0x40", 2)]
    [TestCase("255", 7)]
    [TestCase("0", 0)]
    public void GoTo_ValidOffset_SelectsAndScrollsToRecord(string input, int expectedIndex)
    {
        OpenTestFile();
        int? scrolledTo = null;
        _vm.ScrollRequest.ScrollRequested += index => scrolledTo = index;

        _vm.GoToText = input;
        _vm.GoToCommand.Execute(null);

        Assert.That(_vm.SelectedIndex, Is.EqualTo(expectedIndex));
        Assert.That(scrolledTo, Is.EqualTo(expectedIndex));
    }

    [Test]
    public void GoTo_SameOffsetTwice_RequestsScrollBothTimes()
    {
        OpenTestFile();
        int requests = 0;
        _vm.ScrollRequest.ScrollRequested += _ => requests++;

        _vm.GoToText = "100";
        _vm.GoToCommand.Execute(null);
        _vm.GoToCommand.Execute(null);

        Assert.That(requests, Is.EqualTo(2));
    }

    [TestCase("256")]
    [TestCase("-1")]
    [TestCase("abc")]
    [TestCase("")]
    public void GoTo_InvalidOrOutOfRange_DoesNothing(string input)
    {
        OpenTestFile();
        bool scrolled = false;
        _vm.ScrollRequest.ScrollRequested += _ => scrolled = true;

        _vm.GoToText = input;
        _vm.GoToCommand.Execute(null);

        Assert.That(_vm.CursorOffset, Is.EqualTo(0));
        Assert.That(scrolled, Is.False);
    }

    [Test]
    public void GoTo_PutsTheCursorOnTheOffset()
    {
        OpenTestFile();

        _vm.GoToText = "100";
        _vm.GoToCommand.Execute(null);

        Assert.That(_vm.CursorOffset, Is.EqualTo(100));
        Assert.That(_vm.Inspection!.Int8, Is.EqualTo("100"));
    }

    [Test]
    public void Cursor_WithoutFile_IsNone()
    {
        Assert.That(_vm.CursorOffset, Is.EqualTo(-1));
        Assert.That(_vm.Inspection, Is.Null);
        Assert.That(_vm.HasFile, Is.False);
    }

    [Test]
    public void SelectingARow_MovesTheCursorIntoItInTheSameColumn()
    {
        OpenTestFile();
        _vm.MoveCursorTo(5);

        _vm.SelectedIndex = 2;

        Assert.That(_vm.CursorOffset, Is.EqualTo(2 * 32 + 5));
    }

    [Test]
    public void IsBigEndian_ReadsTheValuesAgain()
    {
        OpenTestFile();
        _vm.MoveCursorTo(1); // bytes 01 02 ...

        _vm.IsBigEndian = true;

        Assert.That(_vm.Inspection!.Int16, Is.EqualTo("258"));
    }

    [TestCase(CursorMove.Left, 100, 99)]
    [TestCase(CursorMove.Left, 0, 0)]
    [TestCase(CursorMove.Right, 100, 101)]
    [TestCase(CursorMove.Right, 255, 255)]
    [TestCase(CursorMove.Up, 100, 68)]
    [TestCase(CursorMove.Up, 20, 20)]
    [TestCase(CursorMove.Down, 100, 132)]
    [TestCase(CursorMove.Down, 240, 240)]
    [TestCase(CursorMove.RowStart, 100, 96)]
    [TestCase(CursorMove.RowEnd, 100, 127)]
    [TestCase(CursorMove.FileStart, 100, 0)]
    [TestCase(CursorMove.FileEnd, 100, 255)]
    public void MoveCursor_ByKey(CursorMove move, long from, long expected)
    {
        OpenTestFile();
        _vm.MoveCursorTo(from);

        _vm.MoveCursorCommand.Execute(new CursorMoveRequest(move));

        Assert.That(_vm.CursorOffset, Is.EqualTo(expected));
    }

    [TestCase(CursorMove.PageDown, 37, 3, 133)]
    [TestCase(CursorMove.PageDown, 37, 10, 229)]  // past the end: the last row, same column
    [TestCase(CursorMove.PageUp, 229, 3, 133)]
    [TestCase(CursorMove.PageUp, 229, 10, 5)]     // past the start: the first row, same column
    public void MoveCursor_ByPage(CursorMove move, long from, int pageRows, long expected)
    {
        OpenTestFile();
        _vm.MoveCursorTo(from);

        _vm.MoveCursorCommand.Execute(new CursorMoveRequest(move, pageRows));

        Assert.That(_vm.CursorOffset, Is.EqualTo(expected));
    }

    [Test]
    public void MoveCursor_DownIntoAShortLastRow_StopsAtTheLastByte()
    {
        _file.Dispose();
        _file = TempFile.WithSequentialBytes(40);
        OpenTestFile();
        _vm.MoveCursorTo(20);

        _vm.MoveCursorCommand.Execute(new CursorMoveRequest(CursorMove.Down));

        Assert.That(_vm.CursorOffset, Is.EqualTo(39));
        Assert.That(_vm.SelectedIndex, Is.EqualTo(1));
    }

    [Test]
    public void GoTo_WithoutFile_DoesNothing()
    {
        bool scrolled = false;
        _vm.ScrollRequest.ScrollRequested += _ => scrolled = true;

        _vm.GoToText = "0";
        _vm.GoToCommand.Execute(null);

        Assert.That(_vm.SelectedIndex, Is.EqualTo(-1));
        Assert.That(scrolled, Is.False);
    }
}
