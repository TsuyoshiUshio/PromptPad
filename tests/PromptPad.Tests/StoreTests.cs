using System.Text;

namespace PromptPad.Tests;

public class StoreTests
{
    const string Japanese = "ログイン画面のバグを直して。\n機密: 社外秘";

    static AttachmentRef Attach(AppStore store, string name, byte[] bytes)
    {
        var r = Attachments.Create(Guid.NewGuid().ToString("N"), name, bytes);
        store.WriteBlob(r.Id, bytes);
        return r;
    }

    [Fact]
    public void Draft_round_trips_japanese_text_and_attachments()
    {
        using var dir = new TempDir();
        var store = new AppStore(dir.Path);
        var a = Attach(store, "設計メモ.txt", "secret"u8.ToArray());
        store.SaveDraft(new Draft(Japanese, [a]));

        var reopened = new AppStore(dir.Path);
        var draft = reopened.LoadDraft(out var corrupted);

        Assert.False(corrupted);
        Assert.Equal(Japanese, draft.Text);
        Assert.Equal("設計メモ.txt", Assert.Single(draft.Attachments).Name);
        Assert.Equal("secret"u8.ToArray(), reopened.ReadBlob(a.Id));
    }

    [Fact]
    public void Nothing_on_disk_contains_plaintext_content_or_filenames()
    {
        using var dir = new TempDir();
        var store = new AppStore(dir.Path);
        var a = Attach(store, "顧客リスト.csv", Encoding.UTF8.GetBytes("password=hunter2"));
        store.SaveDraft(new Draft(Japanese, [a]));
        var history = new List<HistoryEntry>();
        History.Add(history, new Draft(Japanese, [a]), DateTimeOffset.Now);
        store.SaveHistory(history);

        string[] needles = ["ログイン", "社外秘", "顧客リスト", "hunter2"];
        foreach (var file in Directory.EnumerateFiles(dir.Path, "*", SearchOption.AllDirectories))
        {
            var bytes = File.ReadAllBytes(file);
            foreach (var needle in needles)
            {
                Assert.DoesNotContain(needle, Encoding.UTF8.GetString(bytes));
                Assert.DoesNotContain(needle, Encoding.Unicode.GetString(bytes));
            }
        }
    }

    [Fact]
    public void Dpapi_rejects_tampered_ciphertext()
    {
        var cipher = AppStore.Protect("hello"u8.ToArray());
        Assert.Equal("hello"u8.ToArray(), AppStore.Unprotect(cipher));
        cipher[^1] ^= 0xFF;
        Assert.ThrowsAny<System.Security.Cryptography.CryptographicException>(() => AppStore.Unprotect(cipher));
    }

    [Fact]
    public void Corrupted_draft_is_quarantined_not_deleted()
    {
        using var dir = new TempDir();
        var store = new AppStore(dir.Path);
        File.WriteAllBytes(Path.Combine(dir.Path, "draft.dat"), "not encrypted"u8.ToArray());

        var draft = store.LoadDraft(out var corrupted);

        Assert.True(corrupted);
        Assert.True(draft.IsEmpty);
        Assert.Single(Directory.GetFiles(dir.Path, "draft.dat.corrupt-*"));
        store.SaveDraft(new Draft("new", []));
        Assert.Equal("new", store.LoadDraft(out _).Text);
    }

    [Fact]
    public void Corrupted_blob_reads_as_missing()
    {
        using var dir = new TempDir();
        var store = new AppStore(dir.Path);
        var id = Guid.NewGuid().ToString("N");
        File.WriteAllBytes(Path.Combine(store.BlobDir, id + ".dat"), [1, 2, 3]);
        Assert.Null(store.ReadBlob(id));
    }

    [Fact]
    public void Atomic_write_replaces_file_and_leaves_no_temp_files()
    {
        using var dir = new TempDir();
        var path = Path.Combine(dir.Path, "x.dat");
        AppStore.WriteAtomic(path, [1]);
        AppStore.WriteAtomic(path, [2, 3]);
        Assert.Equal([2, 3], File.ReadAllBytes(path));
        Assert.Empty(Directory.GetFiles(dir.Path, "*.tmp"));
    }

    [Fact]
    public void Interrupted_write_leftovers_are_removed_and_old_state_survives()
    {
        using var dir = new TempDir();
        var store = new AppStore(dir.Path);
        store.SaveDraft(new Draft("kept", []));
        File.WriteAllBytes(Path.Combine(dir.Path, "draft.dat.abc.tmp"), [0, 0]);

        var reopened = new AppStore(dir.Path);

        Assert.Equal("kept", reopened.LoadDraft(out _).Text);
        Assert.Empty(Directory.GetFiles(dir.Path, "*.tmp"));
    }

    [Theory]
    [InlineData("..\\..\\evil")]
    [InlineData("C:\\Windows\\win.ini")]
    [InlineData("0123")]
    [InlineData("")]
    public void Blob_ids_that_are_not_generated_guids_are_rejected(string id)
    {
        using var dir = new TempDir();
        var store = new AppStore(dir.Path);
        Assert.Throws<IOException>(() => store.ReadBlob(id));
        Assert.Throws<IOException>(() => store.WriteBlob(id, [1]));
    }

    [Fact]
    public void Junction_in_place_of_the_blob_directory_is_refused()
    {
        using var dir = new TempDir();
        using var elsewhere = new TempDir();
        var blobs = Path.Combine(dir.Path, "blobs");
        var mklink = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe", $"/c mklink /J \"{blobs}\" \"{elsewhere.Path}\"") { CreateNoWindow = true, UseShellExecute = false })!;
        mklink.WaitForExit();
        Assert.Equal(0, mklink.ExitCode);

        Assert.Throws<IOException>(() => new AppStore(dir.Path));
        Directory.Delete(blobs);
    }

    [Fact]
    public void Unreferenced_blobs_are_deleted_and_shared_ones_kept()
    {
        using var dir = new TempDir();
        var store = new AppStore(dir.Path);
        var shared = Attach(store, "a.png", [1]);
        var orphan = Attach(store, "b.png", [2]);

        store.DeleteUnreferencedBlobs(new HashSet<string> { shared.Id });

        Assert.NotNull(store.ReadBlob(shared.Id));
        Assert.Null(store.ReadBlob(orphan.Id));
    }
}
