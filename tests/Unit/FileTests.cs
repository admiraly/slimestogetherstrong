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

public class BackupFolderTests : FolderTests
{
    private static readonly DateTime s_Start = new(2026, 12, 1, 20, 0, 0);
    private BackupFolder Backups => new(At("backups"));

    private string[] Names() => new DirectoryInfo(At("backups")).GetDirectories().Select(d => d.Name).Order(StringComparer.Ordinal).ToArray();

    /// <summary>Backs up one small file.</summary>
    private string Add(DateTime when)
    {
        File.WriteAllText(At("world.sav"), when.ToString("O"));
        return Path.GetFileName(Backups.Add(when, "autosave", new Dictionary<string, string> { ["saves/world.sav"] = At("world.sav") }));
    }

    [Fact]
    public void Everything_is_copied_into_its_folder()
    {
        File.WriteAllText(At("a"), "world");
        File.WriteAllText(At("b"), "guest");
        var backup = Backups.Add(s_Start, "host-start", new Dictionary<string, string> { ["saves/w_1.sav"] = At("a"), ["guests/g.json"] = At("b") });
        Assert.Equal("2026-12-01_20-00-00_host-start", Path.GetFileName(backup));
        Assert.Equal("world", File.ReadAllText(Path.Combine(backup, "saves", "w_1.sav")));
        Assert.Equal("guest", File.ReadAllText(Path.Combine(backup, "guests", "g.json")));
    }

    [Fact]
    public void One_that_fails_halfway_leaves_nothing_and_removes_nothing()
    {
        for (int i = 0; i < BackupFolder.KeepNewest; i++) Add(s_Start.AddMinutes(i));
        var before = Names();
        var files = new[] { KeyValuePair.Create("saves/world.sav", At("world.sav")), KeyValuePair.Create("saves/gone.sav", At("gone.sav")) };
        for (int i = 0; i < 40; i++) Assert.ThrowsAny<IOException>(() => Backups.Add(s_Start.AddDays(1).AddMinutes(i), "autosave", files));
        Assert.Equal(before, Names());
    }

    [Fact]
    public void One_that_a_crash_cut_short_never_counts_and_goes_with_the_next()
    {
        var good = Add(s_Start);
        for (int i = 0; i < 40; i++) Directory.CreateDirectory(Path.Combine(At("backups"), $"2026-12-02_20-00-{i:00}_autosave.unfinished"));
        var next = Add(s_Start.AddDays(2));
        Assert.Equal([good, next], Names());
    }

    /// <summary>Hosting again and again in one evening, or damage nobody notices for weeks: the end of every earlier day stays.</summary>
    [Fact]
    public void Many_on_one_day_never_push_out_the_other_days()
    {
        var lastOfDays = new List<string>();
        for (int day = 0; day < 20; day++)
        {
            string last = "";
            for (int i = 0; i < 40; i++) last = Add(s_Start.AddDays(day).AddMinutes(i));
            lastOfDays.Add(last);
        }
        var names = Names();
        Assert.Subset(names.ToHashSet(), lastOfDays.ToHashSet());
        Assert.Equal(BackupFolder.KeepNewest + 19, names.Length);
    }

    [Fact]
    public void Old_days_go_in_the_end()
    {
        for (int day = 0; day < 100; day++) Add(s_Start.AddDays(day));
        Assert.Equal(BackupFolder.KeepDays, Names().Length);
    }

    [Fact]
    public void With_the_clock_set_back_the_newest_stays_and_no_other_day_is_lost()
    {
        for (int i = 0; i < 40; i++) Add(s_Start.AddYears(50).AddMinutes(i));
        var before = Names();
        var now = Add(s_Start);
        Assert.Equal(before.Append(now).Order(StringComparer.Ordinal), Names());
    }

    [Fact]
    public void What_the_player_put_there_stays()
    {
        Add(s_Start);
        var renamed = "2026-12-01_20-00-00_autosave before the boss";
        Directory.Move(Path.Combine(At("backups"), "2026-12-01_20-00-00_autosave"), Path.Combine(At("backups"), renamed));
        Directory.CreateDirectory(Path.Combine(At("backups"), "mine"));
        for (int day = 1; day < 70; day++) Add(s_Start.AddDays(day));
        Assert.Contains(renamed, Names());
        Assert.Contains("mine", Names());
    }
}
