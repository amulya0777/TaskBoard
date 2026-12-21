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

    public Task<Card?> Edit(string id, string title, string label, string? dueDate) => Update(id, new()
    {
        ["title"] = new(title),
        ["label"] = new(label),
        ["dueDate"] = TextOrNull(dueDate)
    });

    public Task<Card?> Move(string id, string column, decimal order) => Update(id, new()
    {
        ["column"] = new(column),
        ["order"] = Number(order)
    });

    /// <summary>Returns false when there is no such card.</summary>
    public async Task<bool> Delete(string id)
    {
        var result = await db.DeleteItemAsync(new DeleteItemRequest
        {
            TableName = Table,
            Key = new() { ["id"] = new(id) },
            ReturnValues = ReturnValue.ALL_OLD
        });
        return result.Attributes is { Count: > 0 };
    }

    /// <summary>Changes only the given fields. Returns null when there is no such card.</summary>
    private async Task<Card?> Update(string id, Dictionary<string, AttributeValue> changes)
    {
        try
        {
            var result = await db.UpdateItemAsync(new UpdateItemRequest
            {
                TableName = Table,
                Key = new() { ["id"] = new(id) },
                // without this condition, an update to a deleted card would create it again
                ConditionExpression = "attribute_exists(id)",
                // "#name" placeholders because names such as "column" and "order" are reserved words in DynamoDB
                UpdateExpression = "SET " + string.Join(", ", changes.Keys.Select(k => $"#{k} = :{k}")),
                ExpressionAttributeNames = changes.Keys.ToDictionary(k => "#" + k, k => k),
                ExpressionAttributeValues = changes.ToDictionary(c => ":" + c.Key, c => c.Value),
                ReturnValues = ReturnValue.ALL_NEW
            });
            return ToCard(result.Attributes);
        }
        catch (ConditionalCheckFailedException)
        {
            return null;
        }
    }

    private static Card ToCard(Dictionary<string, AttributeValue> item) => new(
        item["id"].S, item["title"].S, item["column"].S, item["label"].S, item["dueDate"].S,
        decimal.Parse(item["order"].N, CultureInfo.InvariantCulture));

    private static AttributeValue Number(decimal value) => new() { N = value.ToString(CultureInfo.InvariantCulture) };

    private static AttributeValue TextOrNull(string? text) => text is null ? new() { NULL = true } : new(text);
}
