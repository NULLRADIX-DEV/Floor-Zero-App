namespace FloorZero.Engine;

internal static class GitEnvironment
{
    // These win over the config of a worktree
    public static void RemoveInherited(IDictionary<string, string?> environment)
    {
        foreach (var key in environment.Keys.Where(IsInherited).ToList())
        {
            environment.Remove(key);
        }
    }

    private static bool IsInherited(string key) =>
        key.ToUpperInvariant() is "GIT_DIR" or "GIT_WORK_TREE" or "GIT_INDEX_FILE" or "GIT_COMMON_DIR"
        || key.StartsWith("GIT_AUTHOR_", StringComparison.OrdinalIgnoreCase)
        || key.StartsWith("GIT_COMMITTER_", StringComparison.OrdinalIgnoreCase);
}
