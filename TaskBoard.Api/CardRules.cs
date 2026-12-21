using System.Globalization;

namespace TaskBoard.Api;

public static class CardRules
{
    public static readonly string[] Columns = ["todo", "doing", "done"];
    public static readonly string[] Labels = ["none", "research", "build", "write", "test"];
    public const int MaxTitleLength = 100;
    public const int MaxCards = 200;

    /// <summary>Returns what is wrong with the input, or null when it is valid.</summary>
    public static string? FindProblem(CardInput input)
    {
        var title = input.Title?.Trim() ?? "";
        if (title.Length is 0 or > MaxTitleLength)
            return $"Enter a title of 1 to {MaxTitleLength} characters.";
        if (input.Label is not null && !Labels.Contains(input.Label))
            return $"Label must be one of: {string.Join(", ", Labels)}.";
        if (!string.IsNullOrEmpty(input.DueDate) &&
            !DateOnly.TryParseExact(input.DueDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
            return "Due date must be a real date written as YYYY-MM-DD.";
        return null;
    }

    public static string? FindProblem(MoveInput input)
    {
        if (!Columns.Contains(input.Column))
            return $"Column must be one of: {string.Join(", ", Columns)}.";
        return input.Index is null or < 0 ? "Index must be 0 or more." : null;
    }

    /// <summary>
    /// Gives the order value that puts a card at <paramref name="index"/> in a sorted column.
    /// Halfway between its neighbours, so only the moved card has to be saved.
    /// </summary>
    // shortcut: about 90 moves into the same gap use up decimal's precision, renumber the column if that ever matters
    public static decimal OrderAt(IReadOnlyList<decimal> sorted, int index)
    {
        if (sorted.Count == 0) return 0;
        if (index <= 0) return sorted[0] - 1;
        if (index >= sorted.Count) return sorted[^1] + 1;
        return (sorted[index - 1] + sorted[index]) / 2;
    }
}
