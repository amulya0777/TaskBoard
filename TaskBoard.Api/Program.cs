using Amazon.DynamoDBv2;
using Microsoft.AspNetCore.RateLimiting;
using TaskBoard.Api;

var builder = WebApplication.CreateBuilder(args);
// Region and credentials come from the environment: the EC2 role on AWS, run-local.ps1 on a PC.
builder.Services.AddSingleton<IAmazonDynamoDB>(_ => new AmazonDynamoDBClient());
builder.Services.AddSingleton<CardStore>();
builder.Services.AddProblemDetails();
// The board has no login, so this caps what a stranger can cost: 300 calls a minute for everyone together.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddFixedWindowLimiter("api", window =>
    {
        window.PermitLimit = 300;
        window.Window = TimeSpan.FromMinutes(1);
    });
});

var app = builder.Build();
app.UseExceptionHandler();
app.UseDefaultFiles();
app.UseStaticFiles(new StaticFileOptions
{
    // makes the browser check for a newer page after each deployment
    OnPrepareResponse = file => file.Context.Response.Headers.CacheControl = "no-cache"
});
app.UseRateLimiter();

var cards = app.MapGroup("/api/cards").RequireRateLimiting("api");

cards.MapGet("/", (CardStore store) => store.GetAll());

cards.MapPost("/", async (CardInput input, CardStore store) =>
{
    if (CardRules.FindProblem(input) is { } problem) return Invalid(problem);

    var all = await store.GetAll();
    if (all.Count >= CardRules.MaxCards) return Invalid($"The board is full. It holds {CardRules.MaxCards} cards.");

    var order = CardRules.OrderAt(OrdersIn(all, "todo"), int.MaxValue);
    var card = new Card(Guid.NewGuid().ToString("N"), input.Title!.Trim(), "todo", input.Label ?? "none", DateOrNull(input), order);
    await store.Add(card);
    return Results.Created($"/api/cards/{card.Id}", card);
});

cards.MapPut("/{id:guid}", async (Guid id, CardInput input, CardStore store) =>
    CardRules.FindProblem(input) is { } problem
        ? Invalid(problem)
        : FoundOrNot(await store.Edit(id.ToString("N"), input.Title!.Trim(), input.Label ?? "none", DateOrNull(input))));

cards.MapPut("/{id:guid}/move", async (Guid id, MoveInput input, CardStore store) =>
{
    if (CardRules.FindProblem(input) is { } problem) return Invalid(problem);

    var others = (await store.GetAll()).Where(c => c.Id != id.ToString("N"));
    var order = CardRules.OrderAt(OrdersIn(others, input.Column!), input.Index!.Value);
    return FoundOrNot(await store.Move(id.ToString("N"), input.Column!, order));
});

cards.MapDelete("/{id:guid}", async (Guid id, CardStore store) =>
    await store.Delete(id.ToString("N")) ? Results.NoContent() : FoundOrNot(null));

app.Run();

static IResult Invalid(string problem) => Results.BadRequest(new { error = problem });

static IResult FoundOrNot(Card? card) =>
    card is null ? Results.NotFound(new { error = "That card no longer exists." }) : Results.Ok(card);

static List<decimal> OrdersIn(IEnumerable<Card> sorted, string column) =>
    sorted.Where(c => c.Column == column).Select(c => c.Order).ToList();

static string? DateOrNull(CardInput input) => string.IsNullOrEmpty(input.DueDate) ? null : input.DueDate;
