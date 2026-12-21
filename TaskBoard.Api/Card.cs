namespace TaskBoard.Api;

public record Card(string Id, string Title, string Column, string Label, string? DueDate, decimal Order);

public record CardInput(string? Title, string? Label, string? DueDate);

public record MoveInput(string? Column, int? Index);
