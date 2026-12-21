using System.Globalization;
using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.Model;

namespace TaskBoard.Api;

/// <summary>Keeps the cards in the DynamoDB table TaskBoardCards, one item per card.</summary>
public class CardStore(IAmazonDynamoDB db)
{
    private const string Table = "TaskBoardCards";

    // shortcut: a scan reads the whole table, fine for one board of up to 200 cards, add a board key and query by it for more
    public async Task<List<Card>> GetAll()
    {
        var cards = new List<Card>();
        var scan = db.Paginators.Scan(new ScanRequest { TableName = Table, ConsistentRead = true });
        await foreach (var page in scan.Responses)
            cards.AddRange(page.Items.Select(ToCard));
        return cards.OrderBy(c => c.Order).ThenBy(c => c.Id, StringComparer.Ordinal).ToList();
    }

    public Task Add(Card card) => db.PutItemAsync(Table, new Dictionary<string, AttributeValue>
    {
        ["id"] = new(card.Id),
        ["title"] = new(card.Title),
        ["column"] = new(card.Column),
        ["label"] = new(card.Label),
        ["dueDate"] = TextOrNull(card.DueDate),
        ["order"] = Number(card.Order)
    });

    private static Card ToCard(Dictionary<string, AttributeValue> item) => new(
        item["id"].S, item["title"].S, item["column"].S, item["label"].S, item["dueDate"].S,
        decimal.Parse(item["order"].N, CultureInfo.InvariantCulture));

    private static AttributeValue Number(decimal value) => new() { N = value.ToString(CultureInfo.InvariantCulture) };

    private static AttributeValue TextOrNull(string? text) => text is null ? new() { NULL = true } : new(text);
}
