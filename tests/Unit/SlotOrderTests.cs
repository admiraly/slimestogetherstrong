using SRMultiplayer.Features;
using Xunit;

public class SlotOrderTests
{
    [Fact]
    public void The_extra_slots_are_last_in_a_save()
    {
        Assert.Equal(new[] { "1", "2", "3", "4", "water", "5", "6" }, SlotOrder.ToSave(new[] { "1", "2", "3", "4", "5", "6", "water" }));
        Assert.Equal(new[] { "1", "2", "3", "4", "5", "6", "water" }, SlotOrder.FromSave(new[] { "1", "2", "3", "4", "water", "5", "6" }));
    }

    [Fact]
    public void A_save_from_the_original_game_has_no_extra_slots()
    {
        Assert.Equal(new[] { "1", "2", "3", "4", null, null, "water" }, SlotOrder.FromSave(new[] { "1", "2", "3", "4", "water" }));
        Assert.Equal(new string?[SlotOrder.Count], SlotOrder.FromSave(new string[0]));
    }

    [Fact]
    public void More_slots_than_there_are_get_ignored()
    {
        Assert.Equal(new[] { 1, 2, 3, 4, 6, 7, 5 }, SlotOrder.FromSave(new[] { 1, 2, 3, 4, 5, 6, 7, 8, 9 }));
    }
}
