using Amazon.DynamoDBv2;
using TaskBoard.Api;

var builder = WebApplication.CreateBuilder(args);
// Region and credentials come from the environment: the EC2 role on AWS, run-local.ps1 on a PC.
builder.Services.AddSingleton<IAmazonDynamoDB>(_ => new AmazonDynamoDBClient());
builder.Services.AddSingleton<CardStore>();
builder.Services.AddProblemDetails();

var app = builder.Build();
app.UseExceptionHandler();
app.UseDefaultFiles();
app.UseStaticFiles();

var cards = app.MapGroup("/api/cards");

cards.MapGet("/", (CardStore store) => store.GetAll());

app.Run();
