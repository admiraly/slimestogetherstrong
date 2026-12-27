using SRMultiplayer.Networking;
using Xunit;

public class RequireTests
{
    private enum Upgrade : byte { None = 0, Walls = 1 }

    [Fact]
    public void Known_values_pass_and_others_are_refused()
    {
        Require.Known(Upgrade.Walls);
        Assert.Throws<InvalidDataException>(() => Require.Known((Upgrade)200));
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(5, true)]
    [InlineData(-1, false)]
    [InlineData(6, false)]
    [InlineData(double.NaN, false)]
    [InlineData(double.PositiveInfinity, false)]
    public void Only_numbers_in_the_range_pass(double value, bool passes)
    {
        var refused = Record.Exception(() => Require.Between(value, 0, 5));
        if (passes) Assert.Null(refused);
        else Assert.IsType<InvalidDataException>(refused);
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void What_is_not_a_number_is_not_finite(double value) => Assert.Throws<InvalidDataException>(() => Require.Finite(value));
}
