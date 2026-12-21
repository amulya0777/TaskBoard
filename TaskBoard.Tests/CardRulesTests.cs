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
}
