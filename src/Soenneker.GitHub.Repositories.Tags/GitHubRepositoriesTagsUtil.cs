using Microsoft.Extensions.Logging;
using Microsoft.Kiota.Abstractions;
using Soenneker.Extensions.String;
using Soenneker.Extensions.Task;
using Soenneker.Extensions.ValueTask;
using Soenneker.GitHub.ClientUtil.Abstract;
using Soenneker.GitHub.OpenApiClient;
using Soenneker.GitHub.OpenApiClient.Repos.Item.Item.Tags;
using Soenneker.GitHub.OpenApiClient.Models;
using Soenneker.GitHub.Repositories.Tags.Abstract;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Soenneker.GitHub.Repositories.Tags;

/// <inheritdoc cref="IGitHubRepositoriesTagsUtil" />
public sealed class GitHubRepositoriesTagsUtil : IGitHubRepositoriesTagsUtil
{
    private readonly ILogger<GitHubRepositoriesTagsUtil> _logger;
    private readonly IGitHubOpenApiClientUtil _gitHubClientUtil;

    public GitHubRepositoriesTagsUtil(ILogger<GitHubRepositoriesTagsUtil> logger, IGitHubOpenApiClientUtil gitHubClientUtil)
    {
        _logger = logger;
        _gitHubClientUtil = gitHubClientUtil;
    }

    public async ValueTask<bool> DoesTagExist(string owner, string repo, string tagName, CancellationToken cancellationToken = default)
    {
        GitHubRepositoriesTagsLog.Exists(_logger, tagName, owner, repo, null);

        GitHubOpenApiClient client = await _gitHubClientUtil.Get(cancellationToken).NoSync();
        return await ContainsTag(client.Repos[owner][repo].Tags, tagName, cancellationToken).NoSync();
    }

    private static async ValueTask<bool> ContainsTag(TagsRequestBuilder endpoint, string tagName, CancellationToken cancellationToken)
    {
        var page = 1;
        Action<RequestConfiguration<TagsRequestBuilder.TagsRequestBuilderGetQueryParameters>> configurePage = config =>
        {
            config.QueryParameters.Page = page;
            config.QueryParameters.PerPage = 100;
        };

        while (true)
        {
            List<Tag>? tags = await endpoint.GetAsync(configurePage, cancellationToken).NoSync();
            if (tags is null)
                return false;

            foreach (Tag tag in tags)
                if (string.Equals(tag.Name, tagName, StringComparison.Ordinal))
                    return true;

            if (tags.Count < 100)
                return false;

            page++;
        }
    }

    public async ValueTask Create(string owner, string repo, string tagName, CancellationToken cancellationToken = default)
    {
        GitHubRepositoriesTagsLog.Create(_logger, tagName, owner, repo, null);

        GitHubOpenApiClient client = await _gitHubClientUtil.Get(cancellationToken);

        var repository = client.Repos[owner][repo];
        FullRepository? repoInfo = await repository.GetAsync(cancellationToken: cancellationToken).NoSync();

        if (repoInfo?.DefaultBranch == null)
            throw new InvalidOperationException("GitHub did not return the repository's default branch.");

        BranchWithProtection? branch =
            await repository.Branches[repoInfo.DefaultBranch].GetAsync(cancellationToken: cancellationToken).NoSync();
        string? latestCommitSha = branch?.Commit?.Sha;

        if (latestCommitSha == null)
            throw new InvalidOperationException("GitHub did not return the default branch's latest commit SHA.");

        // Create a Git tag
        var tagBody = new GitCreateTagRequest
        {
            Tag = tagName,
            Message = $"Tag {tagName}",
            Object = latestCommitSha,
            Type = GitCreateTagRequestType.Commit
        };

        var git = repository.Git;
        GitTag? createdTag = await git.Tags.PostAsync(tagBody, cancellationToken: cancellationToken).NoSync();

        if (createdTag?.Sha == null)
            throw new InvalidOperationException("GitHub did not return the created annotated tag's SHA.");

        // Create a reference to the tag
        var refBody = new GitCreateRefRequest
        {
            Ref = $"refs/tags/{tagName}",
            Sha = createdTag.Sha
        };

        await git.Refs.PostAsync(refBody, cancellationToken: cancellationToken).NoSync();
    }

    public async ValueTask<IReadOnlyList<Tag>> GetAll(string owner, string repo, CancellationToken cancellationToken = default)
    {
        GitHubRepositoriesTagsLog.GetAll(_logger, owner, repo, null);

        GitHubOpenApiClient client = await _gitHubClientUtil.Get(cancellationToken).NoSync();

        List<Tag>? result = null;
        var page = 1;

        var endpoint = client.Repos[owner][repo].Tags;
        Action<RequestConfiguration<TagsRequestBuilder.TagsRequestBuilderGetQueryParameters>> configurePage = config =>
        {
            config.QueryParameters.Page = page;
            config.QueryParameters.PerPage = 100;
        };

        while (true)
        {
            List<Tag>? tags = await endpoint.GetAsync(configurePage, cancellationToken)
                                          .NoSync();

            if (tags is null || tags.Count == 0)
                break;

            if (result == null) result = tags;
            else result.AddRange(tags);

            if (tags.Count < 100)
                break;

            page++;
        }

        return result ?? [];
    }

    public async ValueTask<GitTag> GetTagDetails(string owner, string repo, string tagName, CancellationToken cancellationToken = default)
    {
        GitHubRepositoriesTagsLog.Details(_logger, tagName, owner, repo, null);

        GitHubOpenApiClient client = await _gitHubClientUtil.Get(cancellationToken).NoSync();

        var repository = client.Repos[owner][repo];
        if (!await ContainsTag(repository.Tags, tagName, cancellationToken).NoSync())
            throw new InvalidOperationException($"Tag '{tagName}' does not exist in repository '{owner}/{repo}'.");

        var git = repository.Git;
        GitRef? reference = await git.Ref["tags/" + tagName].GetAsync(cancellationToken: cancellationToken).NoSync();
        string? tagSha = reference?.Object?.Sha;

        if (tagSha == null)
            throw new InvalidOperationException($"GitHub did not return the object SHA for tag '{tagName}'.");

        GitTag? gitTag = await git.Tags[tagSha].GetAsync(cancellationToken: cancellationToken).NoSync();
        return gitTag ?? throw new InvalidOperationException($"GitHub did not return details for annotated tag '{tagName}'.");
    }

    public async ValueTask Delete(string owner, string repo, string tagName, CancellationToken cancellationToken = default)
    {
        GitHubRepositoriesTagsLog.Delete(_logger, tagName, owner, repo, null);

        // First, ensure the tag exists
        bool exists = await DoesTagExist(owner, repo, tagName, cancellationToken).NoSync();

        if (!exists)
            throw new InvalidOperationException($"Tag '{tagName}' does not exist in repository '{owner}/{repo}'.");

        GitHubOpenApiClient client = await _gitHubClientUtil.Get(cancellationToken).NoSync();

        // Delete the tag reference
        await client.Repos[owner][repo].Git.Refs["tags/" + tagName].DeleteAsync(cancellationToken: cancellationToken).NoSync();
    }

    public async ValueTask<GitCommit> GetTagCommit(string owner, string repo, string tagName, CancellationToken cancellationToken = default)
    {
        GitHubRepositoriesTagsLog.Commit(_logger, tagName, owner, repo, null);

        GitHubOpenApiClient client = await _gitHubClientUtil.Get(cancellationToken).NoSync();

        var git = client.Repos[owner][repo].Git;
        // Get the tag reference (use .Git.Ref not .Git.Refs)
        GitRef? reference = await git.Ref["tags/" + tagName].GetAsync(cancellationToken: cancellationToken).NoSync();
        string? tagSha = reference?.Object?.Sha;

        if (tagSha == null)
            throw new InvalidOperationException($"GitHub did not return the object SHA for tag '{tagName}'.");

        GitTag? tag = await git.Tags[tagSha].GetAsync(cancellationToken: cancellationToken).NoSync();
        string? commitSha = tag?.Object?.Sha;

        if (commitSha == null)
            throw new InvalidOperationException($"GitHub did not return the commit SHA for annotated tag '{tagName}'.");

        GitCommit? commit = await git.Commits[commitSha].GetAsync(cancellationToken: cancellationToken).NoSync();
        return commit ?? throw new InvalidOperationException($"GitHub did not return the commit for annotated tag '{tagName}'.");
    }

    public async ValueTask<CommitComparison> Compare(string owner, string repo, string baseTag, string headTag, CancellationToken cancellationToken = default)
    {
        GitHubRepositoriesTagsLog.Compare(_logger, baseTag, headTag, owner, repo, null);

        GitHubOpenApiClient client = await _gitHubClientUtil.Get(cancellationToken).NoSync();

        CommitComparison? comparison =
            await client.Repos[owner][repo].Compare[baseTag + "..." + headTag].GetAsync(cancellationToken: cancellationToken).NoSync();

        return comparison ?? throw new InvalidOperationException($"GitHub did not return a comparison for '{baseTag}...{headTag}'.");
    }

    public async ValueTask<string> GetLatestStableTag(string owner, string repo, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<Tag> tags = await GetAll(owner, repo, cancellationToken).NoSync();

        Version? best = null;
        string? bestTag = null;

        foreach (Tag tag in tags)
        {
            string? name = tag.Name;

            if (name == null)
                continue;

            // Skip prerelease tags
            if (name.ContainsIgnoreCase("-rc") || name.ContainsIgnoreCase("-beta") || name.ContainsIgnoreCase("-alpha"))
                continue;

            // Strip leading 'v' if present
            ReadOnlySpan<char> version = name.StartsWithIgnoreCase("v") ? name.AsSpan(1) : name.AsSpan();

            // Parse into System.Version (handles 1, 1.2, 1.2.3, 1.2.3.4)
            if (!Version.TryParse(version, out Version? v))
                continue; // ignore tags that are not simple semver strings

            if (best is null || v > best)
            {
                best = v;
                bestTag = tag.Name; // keep original tag text
            }
        }

        return bestTag ?? throw new InvalidOperationException($"No stable tag found in {owner}/{repo}.");
    }
}
