using Microsoft.Extensions.Logging;
using System;

namespace Soenneker.GitHub.Repositories.Tags;

internal static class GitHubRepositoriesTagsLog
{
    internal static readonly Action<ILogger, string?, string?, string?, Exception?> Exists =
        LoggerMessage.Define<string?, string?, string?>(LogLevel.Information, default, "Checking if tag {TagName} exists in {Owner}/{Repo}...");

    internal static readonly Action<ILogger, string?, string?, string?, Exception?> Create =
        LoggerMessage.Define<string?, string?, string?>(LogLevel.Information, default, "Creating tag {TagName} in {Owner}/{Repo}...");

    internal static readonly Action<ILogger, string?, string?, Exception?> GetAll =
        LoggerMessage.Define<string?, string?>(LogLevel.Information, default, "Getting all tags for {Owner}/{Repo}...");

    internal static readonly Action<ILogger, string?, string?, string?, Exception?> Details =
        LoggerMessage.Define<string?, string?, string?>(LogLevel.Information, default, "Getting details for tag {TagName} in {Owner}/{Repo}...");

    internal static readonly Action<ILogger, string?, string?, string?, Exception?> Delete =
        LoggerMessage.Define<string?, string?, string?>(LogLevel.Information, default, "Deleting tag {TagName} from {Owner}/{Repo}...");

    internal static readonly Action<ILogger, string?, string?, string?, Exception?> Commit =
        LoggerMessage.Define<string?, string?, string?>(LogLevel.Information, default, "Getting commit for tag {TagName} in {Owner}/{Repo}...");

    internal static readonly Action<ILogger, string?, string?, string?, string?, Exception?> Compare =
        LoggerMessage.Define<string?, string?, string?, string?>(LogLevel.Information, default, "Comparing tags {BaseTag} and {HeadTag} in {Owner}/{Repo}...");
}
