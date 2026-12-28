using System.Collections;
using SRMultiplayer.Ai;
using Xunit;

public class JobTests
{
    private readonly List<string> m_Done = new List<string>();

    [Fact]
    public void Steps_within_steps_are_done_first_and_seconds_are_waited_for()
    {
        IEnumerator Inner() { m_Done.Add("inner"); yield return 1f; m_Done.Add("waited"); }
        IEnumerator Outer() { m_Done.Add("outer"); yield return Inner(); m_Done.Add("back"); yield return null; m_Done.Add("end"); }
        var job = new Job(Outer());

        Assert.True(job.Continue(0.4f));
        Assert.Equal(new[] { "outer", "inner" }, m_Done);
        Assert.True(job.Continue(0.4f));
        Assert.True(job.Continue(0.4f));
        Assert.Equal(new[] { "outer", "inner" }, m_Done);
        Assert.True(job.Continue(0.4f));
        Assert.Equal(new[] { "outer", "inner", "waited", "back" }, m_Done);
        Assert.False(job.Continue(0.4f));
        Assert.Equal("end", m_Done[^1]);
    }

    [Fact]
    public void Going_round_in_circles_does_not_hold_up_the_game()
    {
        int rounds = 0;
        IEnumerator Nothing() { yield break; }
        IEnumerator Circle() { for (; ; ) { rounds++; yield return Nothing(); } }
        var job = new Job(Circle());

        Assert.True(job.Continue(0.1f)); // comes back at all
        int before = rounds;
        Assert.True(job.Continue(0.1f));
        Assert.True(rounds > before);
    }

    [Fact]
    public void An_error_reaches_whoever_runs_it()
    {
        IEnumerator Broken() { yield return null; throw new InvalidOperationException(); }
        IEnumerator Outer() { yield return Broken(); }
        var job = new Job(Outer());

        Assert.True(job.Continue(0.1f));
        Assert.Throws<InvalidOperationException>(() => job.Continue(0.1f));
    }
}
