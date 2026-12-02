using Fuju;
using static Fuju.UI;

namespace Async;

public interface IPublishing
{
    Task PublishAsync(string title, CancellationToken cancellationToken);
}

// snippet: command
public sealed partial class Publisher(IPublishing api) : Component
{
    [State] public partial string Title { get; set; } = "";

    public Command Publish => field ??= new(
        ct => api.PublishAsync(Title, ct),
        canExecute: () => Title.Length > 0);

    protected override Node Build() =>
        Column(
            TextField(() => Title, v => Title = v).TestId("title"),
            Button("Publish", Publish).TestId("publish"),
            Text(() => Publish.IsRunning ? "Publishing" : Publish.Error?.Message ?? "").TestId("status")
        );
}
// endsnippet: command

public interface IUserDirectory
{
    Task<string> GetNameAsync(int id, CancellationToken cancellationToken);
    Task<string[]> SearchAsync(string query, CancellationToken cancellationToken);
}

// snippet: await
public sealed partial class UserCard(IUserDirectory users) : Component
{
    [State] public partial int UserId { get; set; } = 1;

    protected override Node Build() =>
        Await(
            source: () => UserId,
            load: (id, ct) => users.GetNameAsync(id, ct),
            loading: () => Text("Loading"),
            error: e => Text($"Could not load the user: {e.Message}"),
            content: name => Text(name).TestId("name"));
}
// endsnippet: await

// snippet: resource
public sealed partial class UserSearch(IUserDirectory users, TimeProvider time) : Component
{
    [State] public partial string Query { get; set; } = "";

    protected override Node Build()
    {
        Resource<string[]> results = Resource.Create(
            source: () => Query,
            load: (query, ct) => users.SearchAsync(query, ct),
            debounce: TimeSpan.FromMilliseconds(300),
            timeProvider: time);

        return Column(
            TextField(() => Query, v => Query = v).TestId("query"),
            Text(() => results.IsLoading ? "Searching" : "").TestId("busy"),
            Text(() => string.Join(", ", results.Value ?? [])).TestId("results")
        );
    }
}
// endsnippet: resource
