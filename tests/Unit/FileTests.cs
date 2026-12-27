using Newtonsoft.Json;
using SRMultiplayer;
using Xunit;

/// <summary>Each test gets a folder of its own, gone afterwards.</summary>
public abstract class FolderTests : IDisposable
{
    protected readonly DirectoryInfo Folder = Directory.CreateTempSubdirectory();

    public void Dispose() => Folder.Delete(true);

    protected string At(string name) => Path.Combine(Folder.FullName, name);
}

public class SafeFileTests : FolderTests
{
    [Fact]
    public void Keeps_the_previous_version_and_leaves_no_temporary_file()
    {
        var path = At("guest.json");
        SafeFile.WriteAllText(path, "one");
        SafeFile.WriteAllText(path, "two");
        SafeFile.WriteAllText(path, "three");
        Assert.Equal("three", File.ReadAllText(path));
        Assert.Equal("two", File.ReadAllText(SafeFile.BackupOf(path)));
        Assert.Equal(2, Folder.GetFiles().Length);
    }

    [Fact]
    public void A_full_disk_leaves_the_file_as_it_was()
    {
        var path = At("guest.json");
        SafeFile.WriteAllText(path, "one");
        File.CreateSymbolicLink(path + ".tmp", "/dev/full"); // accepts no data, like a full disk
        Assert.ThrowsAny<IOException>(() => SafeFile.WriteAllText(path, "two"));
        Assert.Equal("one", File.ReadAllText(path));
    }
}

public class UserDataFileTests : FolderTests
{
    private const string Id = "50030ab0-a869-4e38-a755-9dd9410de7bc";
    private static readonly string s_Good = JsonConvert.SerializeObject(new UserData { UUID = new Guid(Id), CheckDLC = false, IgnoredMods = ["camera"] }, Formatting.Indented);

    private string File_ => At("userdata.json");
    private string Copy => SafeFile.BackupOf(File_);
    private readonly List<string> m_Log = [];

    private UserData Load() => UserDataFile.Load(File_, m_Log.Add);

    private string[] KeptAside() => Folder.GetFiles("*.bad-*").Select(f => File.ReadAllText(f.FullName)).ToArray();

    private void AssertWhole(string path, string id) => Assert.Equal(id, JsonConvert.DeserializeObject<UserData>(File.ReadAllText(path)).UUID.ToString());

    [Fact]
    public void A_first_start_makes_an_id_that_stays()
    {
        var made = Load();
        Assert.NotEqual(Guid.Empty, made.UUID);
        Assert.True(made.CheckDLC);
        Assert.Equal(made.UUID, Load().UUID);
        AssertWhole(File_, made.UUID.ToString());
        AssertWhole(Copy, made.UUID.ToString());
        Assert.Equal(2, Folder.GetFiles().Length);
    }

    [Fact]
    public void A_good_file_is_read_and_left_alone()
    {
        File.WriteAllText(File_, s_Good);
        var data = Load();
        Assert.Equal(Id, data.UUID.ToString());
        Assert.False(data.CheckDLC);
        Assert.Equal(["camera"], data.IgnoredMods);
        Assert.Equal(s_Good, File.ReadAllText(File_));
        Assert.Empty(m_Log);
    }

    /// <summary>Every character of the file dropped, doubled or replaced in turn: with only the broken file to go by, the ID stays unless the typo is in the ID.</summary>
    [Fact]
    public void No_typo_outside_the_id_loses_it()
    {
        int start = s_Good.IndexOf(Id), end = start + Id.Length;
        for (int i = 0; i < s_Good.Length; i++)
        {
            foreach (var typo in new[] { "", s_Good[i].ToString() + s_Good[i], "#", "\"", "{", "\n" })
            {
                if (i >= start && i < end) continue;
                var broken = s_Good[..i] + typo + s_Good[(i + 1)..];
                foreach (var old in Folder.GetFiles()) old.Delete();
                File.WriteAllText(File_, broken);
                Assert.Equal(Id, Load().UUID.ToString());
                AssertWhole(File_, Id);
                AssertWhole(Copy, Id);
                if (File.ReadAllText(File_) != broken) Assert.Equal([broken], KeptAside());
            }
        }
    }

    /// <summary>The same with the copy of an earlier start there: now a typo in the ID itself is repaired too, unless it makes another ID.</summary>
    [Fact]
    public void With_the_copy_no_typo_at_all_loses_it()
    {
        for (int i = 0; i < s_Good.Length; i++)
        {
            foreach (var typo in new[] { "", s_Good[i].ToString() + s_Good[i], "#", "\"", "{", "\n" })
            {
                foreach (var old in Folder.GetFiles()) old.Delete();
                File.WriteAllText(File_, s_Good);
                Load();
                File.WriteAllText(File_, s_Good[..i] + typo + s_Good[(i + 1)..]);
                Assert.Equal(Id, Load().UUID.ToString());
                AssertWhole(File_, Id);
                AssertWhole(Copy, Id);
                Assert.DoesNotContain(m_Log, ShowsId);
            }
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("\0\0\0\0\0\0")] // what a power cut can leave of a file
    public void An_emptied_file_is_restored_from_its_copy(string left)
    {
        File.WriteAllText(File_, s_Good);
        Load();
        File.WriteAllText(File_, left);
        var data = Load();
        Assert.Equal(Id, data.UUID.ToString());
        Assert.Equal(["camera"], data.IgnoredMods);
        Assert.Equal([left], KeptAside());
    }

    [Fact]
    public void A_missing_file_is_restored_from_its_copy()
    {
        File.WriteAllText(File_, s_Good);
        Load();
        File.Delete(File_);
        Assert.Equal(Id, Load().UUID.ToString());
        AssertWhole(File_, Id);
    }

    [Fact]
    public void Another_id_typed_in_is_used_and_the_old_one_is_kept()
    {
        File.WriteAllText(File_, s_Good);
        Load();
        var other = Guid.NewGuid().ToString();
        File.WriteAllText(File_, s_Good.Replace(Id, other));
        Assert.Equal(other, Load().UUID.ToString());
        Assert.DoesNotContain(m_Log, ShowsId);
        Assert.Contains(Id, Assert.Single(KeptAside()));
    }

    [Fact]
    public void A_full_disk_keeps_the_id_for_this_run_and_the_next()
    {
        var broken = s_Good.Replace("\",", "\"");
        File.WriteAllText(File_, broken);
        File.CreateSymbolicLink(File_ + ".tmp", "/dev/full");
        File.CreateSymbolicLink(Copy + ".tmp", "/dev/full");
        Assert.Equal(Id, Load().UUID.ToString());
        Assert.Equal(broken, File.ReadAllText(File_));
        File.Delete(File_ + ".tmp");
        File.Delete(Copy + ".tmp");
        Assert.Equal(Id, Load().UUID.ToString());
        AssertWhole(File_, Id);
    }

    [Fact]
    public void A_new_id_that_cannot_be_stored_is_an_error()
    {
        File.CreateSymbolicLink(Copy + ".tmp", "/dev/full");
        Assert.ThrowsAny<IOException>(() => Load());
    }

    /// <summary>Logs get shared, and the ID is all it takes to play as someone.</summary>
    private static bool ShowsId(string line) => line.Contains(Id[..8]) || line.Contains(Id[^12..]);
}
