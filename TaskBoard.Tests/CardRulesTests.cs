using TaskBoard.Api;

namespace TaskBoard.Tests;

public class CardRulesTests
{
    [Theory]
    [InlineData("Write the conclusion", "write", "2027-02-28")]
    [InlineData("  Trimmed  ", null, null)]
    [InlineData("No date", "none", "")]
    public void Accepts_valid_cards(string title, string? label, string? dueDate) =>
        Assert.Null(CardRules.FindProblem(new CardInput(title, label, dueDate)));

    [Theory]
    [InlineData(null, "none", null)]
    [InlineData("   ", "none", null)]
    [InlineData("Title", "purple", null)]
    [InlineData("Title", "none", "2027-02-29")]
    [InlineData("Title", "none", "28/02/2027")]
    public void Rejects_bad_cards(string? title, string? label, string? dueDate) =>
        Assert.NotNull(CardRules.FindProblem(new CardInput(title, label, dueDate)));

    [Theory]
    [InlineData(100, true)]
    [InlineData(101, false)]
    public void Limits_title_length(int length, bool valid) =>
        Assert.Equal(valid, CardRules.FindProblem(new CardInput(new string('a', length), null, null)) is null);

    [Theory]
    [InlineData("done", 0, true)]
    [InlineData("archive", 0, false)]
    [InlineData(null, 0, false)]
    [InlineData("done", -1, false)]
    [InlineData("done", null, false)]
    public void Checks_moves(string? column, int? index, bool valid) =>
        Assert.Equal(valid, CardRules.FindProblem(new MoveInput(column, index)) is null);

    [Fact]
    public void First_card_in_a_column_gets_zero() => Assert.Equal(0m, CardRules.OrderAt([], 5));

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(99)]
    public void Card_lands_at_the_requested_place(int index)
    {
        decimal[] column = [1m, 2m, 3m];
        var order = CardRules.OrderAt(column, index);
        Assert.Equal(Math.Min(index, 3), column.Count(o => o < order));
        Assert.DoesNotContain(order, column);
    }

    [Fact]
    public void Same_gap_can_be_used_many_times()
    {
        List<decimal> column = [0m, 1m];
        for (var i = 0; i < 80; i++) column.Insert(1, CardRules.OrderAt(column, 1));
        Assert.Equal(column.Distinct().Order(), column);
    }
}
