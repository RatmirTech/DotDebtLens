var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

// Inline lambda handler: no declared member of its own -> synthesized M:Program#endpoint:{VERB}:{route} node.
app.MapGet("/hello", () => Greeter.Greet());

// Method-group handler: tags the existing GetItem method node as an entrypoint.
app.MapGet("/items/{id}", ItemHandlers.GetItem);

app.Run();

public static class Greeter
{
    public static string Greet() => "Hello World!";
}

public static class ItemHandlers
{
    public static string GetItem(int id) => Repository.Find(id);
}

public static class Repository
{
    public static string Find(int id) => $"item-{id}";
}
