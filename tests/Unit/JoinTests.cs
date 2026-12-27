using System.Net;
using Lidgren.Network;
using SRMultiplayer;
using SRMultiplayer.Networking;
using Xunit;

public class JoinCodeTests
{
    [Fact]
    public void Made_codes_are_valid_and_differ()
    {
        var codes = Enumerable.Range(0, 200).Select(_ => JoinCode.Create()).ToList();
        Assert.All(codes, code => Assert.True(JoinCode.IsValid(code)));
        Assert.Equal(codes.Count, codes.Distinct().Count());
    }

    [Theory]
    [InlineData("abcd-efgh")]
    [InlineData(" ABCD EFGH ")]
    [InlineData("AbCdEfGh")]
    public void However_it_is_typed_it_is_the_same_code(string typed) => Assert.Equal("ABCDEFGH", JoinCode.Normalize(typed));

    [Fact]
    public void Formatting_round_trips()
    {
        var code = JoinCode.Create();
        Assert.Equal(code, JoinCode.Normalize(JoinCode.Format(code)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("ABCDEFG")]
    [InlineData("ABCDEFGHJ")]
    [InlineData("ABCDEFG0")]
    public void Bad_codes_are_invalid(string? code) => Assert.False(JoinCode.IsValid(code));
}

public class JoinRequestTests
{
    private const int Protocol = 1;
    private const string Code = "ABCDEFGH";

    private static JoinRequest Request() => new()
    {
        Protocol = Protocol, Code = Code, PlayerId = Guid.NewGuid(), Username = "Beatrix", Mods = ["a@1", "b@2"], Dlcs = [1, 2, 3],
    };

    private static NetBuffer Written(JoinRequest request)
    {
        var buffer = new NetBuffer();
        request.Write(buffer);
        return buffer;
    }

    [Fact]
    public void A_request_arrives_as_sent()
    {
        var sent = Request();
        var read = JoinRequest.Read(Written(sent), Protocol, Code);
        Assert.Equal(sent.PlayerId, read.PlayerId);
        Assert.Equal(sent.Username, read.Username);
        Assert.Equal(sent.Mods, read.Mods);
        Assert.Equal(sent.Dlcs, read.Dlcs);
    }

    [Fact]
    public void Nothing_after_a_wrong_code_is_read()
    {
        var read = JoinRequest.Read(Written(Request()), Protocol, "HGFEDCBA");
        Assert.Null(read.Username);
        Assert.Empty(read.Mods);
    }

    [Fact]
    public void Every_truncated_request_throws_instead_of_being_half_read()
    {
        var whole = Written(Request());
        for (int bytes = 0; bytes < whole.LengthBytes; bytes++)
        {
            var cut = new NetBuffer { Data = whole.Data.Take(bytes).Concat(new byte[64]).ToArray(), LengthBits = bytes * 8 }; // stale bytes after the end, as in a recycled buffer
            Assert.Throws<NetException>(() => JoinRequest.Read(cut, Protocol, Code));
        }
    }

    [Theory]
    [InlineData(int.MaxValue)]
    [InlineData(-1)]
    public void A_made_up_mod_count_throws_at_once(int count)
    {
        var buffer = new NetBuffer();
        buffer.Write(Protocol);
        buffer.Write(Code);
        buffer.Write(Guid.NewGuid().ToByteArray());
        buffer.Write("Stranger");
        buffer.Write(count);
        Assert.Throws<NetException>(() => JoinRequest.Read(buffer, Protocol, Code));
    }
}

public class NetBufferTests
{
    [Fact]
    public void Reading_past_the_end_throws_for_every_type()
    {
        foreach (var read in new Action<NetBuffer>[]
        {
            b => b.ReadBoolean(), b => b.ReadByte(), b => b.ReadByte(3), b => b.ReadInt16(), b => b.ReadUInt16(), b => b.ReadInt32(), b => b.ReadUInt32(),
            b => b.ReadUInt32(5), b => b.ReadInt64(), b => b.ReadFloat(), b => b.ReadDouble(), b => b.ReadString(), b => b.ReadBytes(1), b => b.ReadVariableUInt32(), b => b.ReadCount(),
        })
        {
            Assert.Throws<NetException>(() => read(new NetBuffer { Data = new byte[64], LengthBits = 0 }));
        }
    }

    [Fact]
    public void A_string_longer_than_the_message_throws()
    {
        var buffer = new NetBuffer();
        buffer.WriteVariableUInt32(int.MaxValue);
        Assert.Throws<NetException>(() => buffer.ReadString());
    }

    [Fact]
    public void Bytes_at_the_very_end_can_be_read_when_not_byte_aligned()
    {
        var buffer = new NetBuffer();
        buffer.Write(true);
        buffer.Write(new byte[] { 1, 2, 3 });
        buffer.ReadBoolean();
        Assert.Equal(new byte[] { 1, 2, 3 }, buffer.ReadBytes(3));
        Assert.Throws<NetException>(() => buffer.ReadBytes(1));
    }

    [Fact]
    public void Large_messages_survive_growing()
    {
        var buffer = new NetBuffer();
        for (int i = 0; i < 100_000; i++) buffer.Write(i);
        for (int i = 0; i < 100_000; i++) Assert.Equal(i, buffer.ReadInt32());
    }
}

public class PrivateNetworkTests
{
    [Theory]
    [InlineData("127.0.0.1", true)]
    [InlineData("192.168.1.20", true)]
    [InlineData("10.0.0.1", true)]
    [InlineData("172.16.0.1", true)]
    [InlineData("172.32.0.1", false)]
    [InlineData("100.100.1.1", true)]
    [InlineData("100.128.0.1", false)]
    [InlineData("8.8.8.8", false)]
    [InlineData("::ffff:192.168.1.20", true)]
    [InlineData("::ffff:8.8.8.8", false)]
    [InlineData("fd7a:115c:a1e0::1", true)]
    [InlineData("2001:4860:4860::8888", false)]
    public void Tells_home_from_the_internet(string address, bool expected) => Assert.Equal(expected, PrivateNetwork.Contains(IPAddress.Parse(address)));
}

public class SafeFileTests
{
    [Fact]
    public void Keeps_the_previous_version_and_leaves_no_temporary_file()
    {
        var folder = Directory.CreateTempSubdirectory();
        try
        {
            var path = Path.Combine(folder.FullName, "guest.json");
            SafeFile.WriteAllText(path, "one");
            SafeFile.WriteAllText(path, "two");
            SafeFile.WriteAllText(path, "three");
            Assert.Equal("three", File.ReadAllText(path));
            Assert.Equal("two", File.ReadAllText(SafeFile.BackupOf(path)));
            Assert.Equal(2, folder.GetFiles().Length);
        }
        finally { folder.Delete(true); }
    }
}
