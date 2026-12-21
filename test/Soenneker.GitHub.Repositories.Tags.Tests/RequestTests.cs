using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using System.Linq;
using System.Text.Json;

namespace Soenneker.GitHub.Repositories.Tags.Tests;

public sealed class RequestTests
{
    [Test]
    public async Task Lookup_stops_at_the_first_exact_match(CancellationToken cancellationToken)
    {
        string first = JsonSerializer.Serialize(Enumerable.Range(1, 100).Select(n => new { name = $"v{n}" }));
        string last = """[{"name":"v101"}]""";
        using var client = new LocalGitHubClient(uri => uri.Query.Contains("page=2", StringComparison.Ordinal) ? last : first);
        var util = new GitHubRepositoriesTagsUtil(NullLogger<GitHubRepositoriesTagsUtil>.Instance, client);

        foreach (var (tag, expected, calls) in new[] { ("v1", true, 1), ("v101", true, 2), ("V1", false, 2) })
        {
            int before = client.Calls;
            bool found = await util.DoesTagExist("owner", "repo", tag, cancellationToken);
            if (found != expected || client.Calls - before != calls)
                throw new InvalidOperationException($"Unexpected lookup result or page count for {tag}.");
        }

        var all = await util.GetAll("owner", "repo", cancellationToken);
        if (all.Count != 101)
            throw new InvalidOperationException("Listing must still include every page.");
    }
}
